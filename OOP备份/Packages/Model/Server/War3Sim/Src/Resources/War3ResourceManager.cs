using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Threading;
using ET.OpenWC3.War3Formats.Text;
using ET.War3Net.IO.Mpq;

namespace ET.OpenWC3;

/// <summary>
/// Warcraft III 统一资源入口。按地图导入、补丁/资料片、本地化、基础包的顺序解析资源。
/// </summary>

[EnableClass]
public sealed class War3ResourceManager : IDisposable
{
    [StaticField]
    public static readonly IReadOnlyList<string> GameArchiveOrderLowToHigh =
        new[] { "War3.mpq", "War3x.mpq", "War3Local.mpq", "War3xLocal.mpq", "War3Patch.mpq" };

    readonly List<ResourceArchive> _sources = new();
    readonly Dictionary<string, ResourceArchive> _gameArchives =
        new(StringComparer.OrdinalIgnoreCase);
    ResourceArchive _mapArchive;
    ResourceArchive _campaignArchive;
    bool _disposed;
    readonly object _templateSync = new();
    readonly Dictionary<(Type Type, string Path, string Variant), object> _templates = new();
    readonly Dictionary<(Type Type, string Path, string Variant), string> _templateSources = new();

    public long ReadRequests { get; private set; }
    public long ReadSuccesses { get; private set; }
    public long BytesRead { get; private set; }
    public long ExistsRequests { get; private set; }

    internal War3ArchiveLease OpenArchiveFile(string path) => AcquireArchive(path, () => File.OpenRead(path));

    War3ArchiveLease AcquireArchive(string path, Func<Stream> open)
    {
        path = Path.GetFullPath(path);
        if (OperatingSystem.IsWindows()) path = path.ToUpperInvariant();
        var key = new War3ArchiveLease.ArchiveKey(path);
        lock (this._archiveSync)
        {
            if (!this._archives.TryGetValue(key, out War3ArchiveLease.SharedArchive shared)
                || Volatile.Read(ref shared.References) <= 0)
            {
                shared = War3ArchiveLease.Create(open(), key);
                this._archives[key] = shared;
            }
            Interlocked.Increment(ref shared.References);
            return new War3ArchiveLease(shared);
        }
    }

    public string War3Directory { get; }
    public string MapPath { get; }
    public War3GameEdition Edition { get; }
    public War3MapCompatibility Compatibility { get; }

    readonly object _archiveSync = new();
    readonly Dictionary<War3ArchiveLease.ArchiveKey, War3ArchiveLease.SharedArchive> _archives = new();


    public War3ResourceManager(string war3Directory, string mapPath = null, char? tileset = null,
        IReadOnlyList<string> gameArchiveNames = null,War3GameEdition? edition = null)
    {
        War3Directory = Path.GetFullPath(
            string.IsNullOrWhiteSpace(war3Directory) ? "." : war3Directory);
        MapPath = string.IsNullOrWhiteSpace(mapPath) ? null : Path.GetFullPath(mapPath);

        try
        {
            if (MapPath != null) OpenFileArchive(MapPath, null);
            // Campaign imports/object data sit in the outer W3N. They have lower
            // priority than the current map and higher priority than game MPQs.
            if (War3CampaignResourceRegistry.TryGetCampaign(MapPath,out string campaignPath))
            {
                ResourceArchive currentMap=_mapArchive;
                OpenFileArchive(campaignPath, null);
                _campaignArchive=new ResourceArchive(_mapArchive.Lease, "Campaign", _mapArchive.Prefix);
                _sources[^1]=_campaignArchive;
                _mapArchive=currentMap;
            }
            // Map/campaign imports win; the selected mod overrides installed game data.
            // Android freezes this list at startup so process-wide caches cannot mix mods.
            foreach (string modPath in War3ModLibrary.SessionArchives)
                _sources.Add(new ResourceArchive(OpenArchiveFile(modPath), "Mod"));
            int tilesetInsertIndex = _sources.Count;
            if(edition.HasValue&&!Enum.IsDefined(edition.Value))
                throw new ArgumentOutOfRangeException(nameof(edition));
            foreach (string name in (gameArchiveNames ?? GameArchiveOrderLowToHigh).Reverse())
            {
                OpenGameArchive(name);
            }
            Edition=edition??(_gameArchives.ContainsKey("War3x.mpq")
                ?War3GameEdition.TheFrozenThrone:War3GameEdition.ReignOfChaos);
            Compatibility=War3MapCompatibility.Read(Read("war3map.w3i"),Edition);
            if(_mapArchive!=null)MountDataProfile(Compatibility.DataProfile,tilesetInsertIndex);

            if (tileset.HasValue)
                OpenNestedArchive($"{char.ToUpperInvariant(tileset.Value)}.mpq", tilesetInsertIndex);
        }
        catch
        {
            Dispose();
            throw;
        }
    }


    void MountDataProfile(string prefix,int insertIndex)
    {
        // 020f70 chooses the source archive by installed edition (029930),
        // while the directory suffix uses the running edition (b592f0).
        // Both patch mounts name the same view; the priority-12 one wins.
        bool expansion=_gameArchives.ContainsKey("War3x.mpq");
        var views=new List<ResourceArchive>();
        foreach(string name in new[]{"War3Patch.mpq",expansion?"War3xLocal.mpq":"War3Local.mpq",
            expansion?"War3x.mpq":"War3.mpq"})
            if(_gameArchives.TryGetValue(name,out var source))
                views.Add(new ResourceArchive(source.Lease, source.Name, prefix+"\\"));
        _sources.InsertRange(insertIndex,views);
    }

    public bool Exists(string path)
    {
        ThrowIfDisposed();
        ExistsRequests++;
        string normalized = War3PathText.Normalize(path);
        if (ExistsExactNormalized(normalized)) return true;
        if(_campaignArchive!=null&&TryCampaignAlias(normalized,out string campaignAlias)
            &&SafeExists(_campaignArchive.Archive,campaignAlias))return true;
        return _mapArchive != null
            && ((War3MapResourceAliases.TryResolve(MapPath, normalized, out string alias)
                && SafeExists(_mapArchive.Archive, alias))
                || (normalized.Length > 0 && normalized.IndexOf('\\') < 0
                    && SafeExists(_mapArchive.Archive, @"war3mapImported\" + normalized)));
    }


    public byte[] Read(string path)
    {
        TryRead(path, out byte[] data);
        return data;
    }

    /// <summary>
    /// Loads immutable CPU resource data once per archive entry and parser variant.
    /// Live managers share the template; callers must keep mutable instance/GPU state separate.
    /// Missing paths and parser failures are cached for this resource context's lifetime.
    /// </summary>
    public T ReadParsed<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>(string path, Func<byte[], T> parse, string variant = "") where T : class
        => ReadParsed(path, parse, out _, variant);

    public T ReadParsed<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>(string path, Func<byte[], T> parse, out string sourceName,
        string variant = "") where T : class
    {
        ArgumentNullException.ThrowIfNull(parse);
        string normalized = War3PathText.Normalize(path);
        var key = (typeof(T), normalized.ToUpperInvariant(), variant ?? "");
        lock (_templateSync)
        {
            ThrowIfDisposed();
            if (!_templates.TryGetValue(key, out object cached))
            {
                cached = new Lazy<T>(() =>
                {
                    T value = ResolveParsed(normalized, parse, key.Item3, out string origin);
                    _templateSources[key] = origin;
                    return value;
                });
                _templates.Add(key, cached);
            }
            T result = ((Lazy<T>)cached).Value;
            sourceName = _templateSources.GetValueOrDefault(key);
            return result;
        }
    }

    T ResolveParsed<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>(string normalized, Func<byte[], T> parse, string variant,
        out string sourceName) where T : class
    {
        foreach (ResourceArchive source in SourcesFor(normalized))
        {
            sourceName = source.Description;
            if (TryReadParsed(source, normalized, parse, variant, out T value)) return value;
            if (ReferenceEquals(source, _campaignArchive)
                && TryCampaignAlias(normalized, out string campaignAlias)
                && TryReadParsed(source, campaignAlias, parse, variant, out value)) return value;
        }
        if (_mapArchive != null)
        {
            sourceName = _mapArchive.Name;
            if (War3MapResourceAliases.TryResolve(MapPath, normalized, out string alias)
                && TryReadParsed(_mapArchive, alias, parse, variant, out T value)) return value;
            if (normalized.Length > 0 && normalized.IndexOf('\\') < 0
                && TryReadParsed(_mapArchive, @"war3mapImported\" + normalized, parse, variant, out value)) return value;
        }
        sourceName = null;
        return null;
    }

    bool TryReadParsed<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>(ResourceArchive source, string path, Func<byte[], T> parse,
        string variant, out T value) where T : class
    {
        path=source.Prefix+path;
        var key = (typeof(T), path.ToUpperInvariant(), variant);
        lock (source.Archive)
        {
            if (!source.Lease.Templates.TryGetValue(key, out object cached))
            {
                if (!TryReadLocked(source.Archive, path, out byte[] data, out _))
                {
                    value = null;
                    return false;
                }
                RecordRead(data);
                ReadRequests++;
                cached = new Lazy<T>(() => parse(data));
                source.Lease.Templates.Add(key, cached);
            }
            value = ((Lazy<T>)cached).Value;
            return true;
        }
    }

    public bool TryRead(string path, out byte[] data)
        => TryRead(path, out data, out _);

    /// <summary>Reads a resource and reports the archive layer that supplied it.</summary>
    public bool TryRead(string path, out byte[] data, out string sourceName)
    {
        ThrowIfDisposed();
        ReadRequests++;
        string normalized = War3PathText.Normalize(path);
        foreach (ResourceArchive source in SourcesFor(normalized))
        {
            if (TryRead(source.Archive, source.Prefix+normalized, out data))
            {
                RecordRead(data);
                sourceName = source.Description;
                return true;
            }
            if(ReferenceEquals(source,_campaignArchive)
                &&TryCampaignAlias(normalized,out string campaignAlias)
                &&TryRead(source.Archive,campaignAlias,out data))
            {
                RecordRead(data);
                sourceName = source.Name;
                return true;
            }
        }
        if (_mapArchive != null
            && War3MapResourceAliases.TryResolve(MapPath, normalized, out string alias)
            && TryRead(_mapArchive.Archive, alias, out data))
        {
            RecordRead(data);
            sourceName = _mapArchive.Name;
            return true;
        }
        // ★ 地图导入的自定义模型/纹理/音效在 WC3 里统一落在 war3mapImported\ 下,
        // 而地图的物体数据(w3u/w3t/w3a)可能**只存裸文件名**(实测 铁匠防御.w3x 的
        // h00Q/h02G/h00C 三个单位分别写 "oyle.mdl"/"Ward.mdl"/"pogryph.mdl")。
        // 原版就是按 war3mapImported 解析裸名; 我们此前只用裸名去各归档根目录找,
        // 于是地图导入的模型一律判 "MDX 未找到", 连带单位头像也加载不出来。
        // 只对**不含目录分隔符**的裸名生效 —— 带路径的请求不做这层猜测, 避免误命中。
        if (_mapArchive != null && normalized.Length > 0 && normalized.IndexOf('\\') < 0
            && TryRead(_mapArchive.Archive, @"war3mapImported\" + normalized, out data))
        {
            RecordRead(data);
            sourceName = _mapArchive.Name;
            return true;
        }
        data = null;
        sourceName = null;
        return false;
    }

    IEnumerable<ResourceArchive> SourcesFor(string normalized)
    {
        if (!PrefersLocalizedArchive(normalized)) return _sources;

        // Explicit map/W3N imports remain above every installed language layer.
        var ordered = new List<ResourceArchive>(_sources.Count);
        ordered.AddRange(_sources.Where(source => !_gameArchives.ContainsValue(source)));
        AddGameArchive(ordered, "War3xLocal.mpq");
        AddGameArchive(ordered, "War3Local.mpq");
        ordered.AddRange(_sources.Where(source => _gameArchives.ContainsValue(source)
            && !source.Name.Equals("War3xLocal.mpq", StringComparison.OrdinalIgnoreCase)
            && !source.Name.Equals("War3Local.mpq", StringComparison.OrdinalIgnoreCase)));
        return ordered;
    }

    void AddGameArchive(List<ResourceArchive> ordered, string name)
    {
        if (_gameArchives.TryGetValue(name, out ResourceArchive source)) ordered.Add(source);
    }

    /// <summary>Returns true for installed resources whose contents vary by language.</summary>
    public static bool PrefersLocalizedArchive(string path)
    {
        string normalized = War3PathText.Normalize(path);
        string extension = Path.GetExtension(normalized);
        bool audio = extension.Equals(".wav", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".flac", StringComparison.OrdinalIgnoreCase);
        if (audio && (normalized.StartsWith("Units\\", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("Sound\\Dialogue\\", StringComparison.OrdinalIgnoreCase)))
            return true;
        if (normalized.StartsWith("UI\\Captions\\", StringComparison.OrdinalIgnoreCase))
            return true;
        return normalized.Equals("UI\\SoundInfo\\UnitAckSounds.slk",
            StringComparison.OrdinalIgnoreCase);
    }

    void RecordRead(byte[] data)
    {
        ReadSuccesses++;
        BytesRead += data?.LongLength ?? 0;
    }

    public string ReadText(string path, Encoding encoding = null)
    {
        byte[] data = Read(path);
        return data == null ? "" : DecodeText(data, encoding);
    }

    /// <summary>
    /// Native 1.27 database loading opens one SLK/profile file from the mounted
    /// archive stack. It does not combine the same filename from older MPQs.
    /// Presentation-language preferences do not change database file priority.
    /// </summary>
    public string ReadDatabaseText(string path, out bool custom)
    {
        ThrowIfDisposed();
        string normalized = War3PathText.Normalize(path);
        foreach (ResourceArchive source in _sources)
        {
            ReadRequests++;
            if (!TryRead(source.Archive, source.Prefix+normalized, out byte[] data, out Exception error))
            {
                if (error != null) throw new InvalidDataException(
                    $"Cannot read database {normalized} from {source.Name}", error);
                continue;
            }
            RecordRead(data);
            custom = ReferenceEquals(source, _mapArchive) || ReferenceEquals(source, _campaignArchive);
            return War3TextEncoding.DecodeProfile(data);
        }
        custom = false;
        return "";
    }

    /// <summary>
    /// Reads exact text entries from every resource layer, lowest priority first.
    /// For sparse configuration tables whose keys must inherit through game,
    /// campaign and map archives, rather than replacing the entire file.
    /// </summary>
    public IEnumerable<string> ReadTextLayersLowToHigh(string path)
    {
        ThrowIfDisposed();
        string normalized=War3PathText.Normalize(path);
        foreach(ResourceArchive source in SourcesFor(normalized).Reverse())
        {
            ReadRequests++;
            if(!TryRead(source.Archive,source.Prefix+normalized,out byte[] data))continue;
            RecordRead(data);
            yield return DecodeText(data,null);
        }
    }

    /// <summary>Shares immutable parsed text using the same Warcraft text decoding as ReadText.</summary>
    public T ReadParsedText<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>(string path, Func<string, T> parse) where T : class =>
        ReadParsed(path, bytes => parse(DecodeText(bytes, null)), "warcraft-text");

    public byte[] ReadFromGameArchive(string archiveName, string path)
    {
        return TryReadFromGameArchive(archiveName, path, out byte[] data, out _) ? data : null;
    }

    /// <summary>Reads one exact installed MPQ and preserves decompression errors for diagnostics.</summary>
    public bool TryReadFromGameArchive(string archiveName, string path, out byte[] data,
        out string error)
    {
        ThrowIfDisposed();
        data = null;
        error = null;
        if (!_gameArchives.TryGetValue(archiveName ?? "", out ResourceArchive source))
        {
            error = $"archive not open: {archiveName}";
            return false;
        }
        if (TryRead(source.Archive, War3PathText.Normalize(path), out data, out Exception exception))
            return true;
        error = exception?.ToString();
        return false;
    }

    public string ReadTextFromGameArchive(string archiveName, string path,
        Encoding encoding = null)
    {
        byte[] data = ReadFromGameArchive(archiveName, path);
        return data == null ? "" : DecodeText(data, encoding);
    }

    static bool TryCampaignAlias(string normalized,out string alias)
    {
        alias=normalized.ToLowerInvariant() switch
        {
            "war3map.w3u"=>"war3campaign.w3u",
            "war3map.w3t"=>"war3campaign.w3t",
            "war3map.w3a"=>"war3campaign.w3a",
            "war3map.w3b"=>"war3campaign.w3b",
            "war3map.w3d"=>"war3campaign.w3d",
            "war3map.w3h"=>"war3campaign.w3h",
            "war3map.w3q"=>"war3campaign.w3q",
            "war3map.imp"=>"war3campaign.imp",
            _=>null,
        };
        return alias!=null;
    }

    void OpenFileArchive(string path, string gameArchiveName)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            if (gameArchiveName == null) throw new FileNotFoundException("Map/campaign archive missing", path);
            return;
        }
        War3ArchiveLease lease = null;
        try
        {
            lease = OpenArchiveFile(path);
            var source = new ResourceArchive(lease,
                gameArchiveName ?? (MapPath != null && Path.GetFullPath(path).Equals(MapPath,
                    StringComparison.OrdinalIgnoreCase) ? "Map" : "Archive"));
            _sources.Add(source);
            if (gameArchiveName == null) _mapArchive = source;
            if (gameArchiveName != null) _gameArchives[gameArchiveName] = source;
            lease = null;
        }
        catch
        {
            lease?.Dispose();
            if (gameArchiveName == null) throw;
        }
    }

    void OpenGameArchive(string archiveName)
    {
        OpenFileArchive(Path.Combine(War3Directory, archiveName), archiveName);
    }

    void OpenNestedArchive(string path, int insertIndex)
    {
        byte[] bytes = Read(path);
        if (bytes == null || bytes.Length < 4) return;
        MemoryStream stream = null;
        try
        {
            stream = new MemoryStream(bytes, writable: false);
            var source = new ResourceArchive(War3ArchiveLease.Own(stream), path);
            _sources.Insert(Math.Clamp(insertIndex, 0, _sources.Count), source);
            stream = null;
        }
        catch
        {
            stream?.Dispose();
        }
    }

    static bool SafeExists(MpqArchive archive, string path)
    {
        try { lock (archive) return archive.FileExists(path); }
        catch { return false; }
    }

    bool ExistsExactNormalized(string normalized) =>
        _sources.Any(source => SafeExists(source.Archive, source.Prefix+normalized));

    static bool TryRead(MpqArchive archive, string path, out byte[] data)
        => TryRead(archive, path, out data, out _);

    static bool TryRead(MpqArchive archive, string path, out byte[] data,
        out Exception exception)
    {
        // MPQ entry streams seek the shared backing stream during decompression.
        lock (archive) return TryReadLocked(archive, path, out data, out exception);
    }

    static bool TryReadLocked(MpqArchive archive, string path, out byte[] data,
        out Exception exception)
    {
        data = null;
        exception = null;
        try
        {
            if (!archive.FileExists(path)) return false;
            var failures = new List<Exception>();
            foreach (MpqEntry entry in archive.GetMpqEntries(path, locale: null,
                orderByBlockIndex: true))
            {
                try
                {
                    using Stream source = archive.OpenFile(entry);
                    if (!source.CanRead)
                    {
                        failures.Add(new NotSupportedException(
                            $"unreadable MPQ entry flags={entry.Flags}, compressed={entry.CompressedSize}, file={entry.FileSize}"));
                        continue;
                    }
                    if (source.Length > int.MaxValue)
                        throw new InvalidDataException($"MPQ entry is too large: {source.Length} bytes");
                    data = new byte[(int)source.Length];
                    int offset = 0;
                    while (offset < data.Length)
                    {
                        int read = source.Read(data, offset, data.Length - offset);
                        if (read == 0)
                            throw new EndOfStreamException(
                                $"MPQ entry ended at {offset} of {data.Length} bytes: {path}");
                        offset += read;
                    }
                    return true;
                }
                catch (Exception caught)
                {
                    failures.Add(caught);
                    data = null;
                }
            }
            if (failures.Count > 0)
                throw new AggregateException($"No readable MPQ locale entry for {path}", failures);
            return false;
        }
        catch (Exception caught)
        {
            exception = caught;
            return false;
        }
    }

    static string DecodeText(byte[] data, Encoding encoding)
    {
        if (encoding == null) return War3TextEncoding.Decode(data);
        using var reader = new StreamReader(new MemoryStream(data, writable: false),
            encoding, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (ResourceArchive source in _sources.DistinctBy(source=>source.Lease))
        {
            source.Lease.Dispose();
        }
        _sources.Clear();
        lock (_archiveSync) _archives.Clear();
        _gameArchives.Clear();
        _mapArchive = null;
        _campaignArchive = null;
        _templates.Clear();
        _templateSources.Clear();
    }

    [EnableClass]
    sealed class ResourceArchive
    {
        public readonly War3ArchiveLease Lease;
        public readonly string Name;
        public readonly string Prefix;

        public ResourceArchive(War3ArchiveLease Lease, string Name, string Prefix = "")
        {
            this.Lease = Lease;
            this.Name = Name;
            this.Prefix = Prefix;
        }

        public MpqArchive Archive => Lease.Archive;
        public string Description => Prefix.Length==0?Name:Name+":"+Prefix.TrimEnd('\\');
    }
}
