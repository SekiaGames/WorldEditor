using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using ET.War3Net.IO.Mpq;

namespace ET.OpenWC3;

/// <summary>Shares an open archive only while resource owners are alive.</summary>
[EnableClass]
internal sealed class War3ArchiveLease : IDisposable
{
    SharedArchive _shared;

    internal War3ArchiveLease(SharedArchive shared)
    {
        this._shared = shared;
    }
    public MpqArchive Archive => this._shared.Archive;
    // Access under Archive's lock. Only immutable CPU data belongs here.
    public Dictionary<(Type Type, string Path, string Variant), object> Templates => this._shared.Templates;

    public static War3ArchiveLease Own(Stream stream)
    {
        SharedArchive shared = Create(stream, null);
        shared.References = 1;
        return new War3ArchiveLease(shared);
    }

    internal static SharedArchive Create(Stream stream, ArchiveKey? key)
    {
        try { return new SharedArchive(key, stream, MpqArchive.Open(stream)); }
        catch { stream.Dispose(); throw; }
    }

    public void Dispose()
    {
        SharedArchive shared = Interlocked.Exchange(ref this._shared, null);
        if (shared == null) return;
        if (Interlocked.Decrement(ref shared.References) > 0) return;
        try { shared.Archive.Dispose(); }
        finally { shared.Stream.Dispose(); }
    }

    public readonly struct ArchiveKey : System.IEquatable<ArchiveKey>
    {
        public readonly string Path;

        public ArchiveKey(string Path) { this.Path = Path; }

        public bool Equals(ArchiveKey other) => string.Equals(Path, other.Path, System.StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is ArchiveKey other && Equals(other);
        public override int GetHashCode() => Path == null ? 0 : System.StringComparer.Ordinal.GetHashCode(Path);
        public static bool operator ==(ArchiveKey left, ArchiveKey right) => left.Equals(right);
        public static bool operator !=(ArchiveKey left, ArchiveKey right) => !left.Equals(right);
    }

    [ET.EnableClass]
    public sealed class SharedArchive
    {
        public readonly ArchiveKey? Key;
        public readonly Stream Stream;
        public readonly MpqArchive Archive;
        public readonly Dictionary<(Type Type, string Path, string Variant), object> Templates = new();
        public int References;

        public SharedArchive(ArchiveKey? key, Stream stream, MpqArchive archive)
        {
            Key = key;
            Stream = stream;
            Archive = archive;
        }
    }
}
