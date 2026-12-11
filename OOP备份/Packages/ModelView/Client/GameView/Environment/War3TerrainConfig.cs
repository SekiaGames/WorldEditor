using TerrainData = ET.OpenWC3.MapBrowser.TerrainData;
using Godot;
using System;
using ET.Tables;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

[EnableClass]
public sealed class War3TerrainConfig
{
    public readonly struct GroundType
    {
        public readonly string TexturePath;
        public readonly string Name;

        public GroundType(string TexturePath, string Name)
        {
            this.TexturePath = TexturePath;
            this.Name = Name;
        }
    }

    public readonly struct CliffType
    {
        public readonly string TexturePath;
        public readonly string CliffModelDirectory;
        public readonly string RampModelDirectory;
        public readonly string GroundTile;
        public readonly string UpperTile;

        public CliffType(string TexturePath, string CliffModelDirectory, string RampModelDirectory, string GroundTile, string UpperTile)
        {
            this.TexturePath = TexturePath;
            this.CliffModelDirectory = CliffModelDirectory;
            this.RampModelDirectory = RampModelDirectory;
            this.GroundTile = GroundTile;
            this.UpperTile = UpperTile;
        }
    }

    public const string DefaultBlightPath = "TerrainArt/Blight/Ashen_Blight.blp";

    private readonly Dictionary<string, GroundType> _ground = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CliffType> _cliffs = new(StringComparer.OrdinalIgnoreCase);
    private War3WaterConfig? _water;

    [StaticField]
    public static War3TerrainConfig Current { get; private set; }

    public static void SetCurrent(War3TerrainConfig config) => Current = config;

    public char Tileset { get; private init; }

    public string BlightTexturePath { get; private init; } = DefaultBlightPath;

    public int GroundCount => _ground.Count;

    public int CliffCount => _cliffs.Count;

    public static War3TerrainConfig Load(TerrainData terrain)
    {
        var config = new War3TerrainConfig
        {
            Tileset = terrain.Corners == null ? 'A' : terrain.Tileset,
            BlightTexturePath = BlightPathFor(terrain.Corners == null ? 'A' : terrain.Tileset),
        };
        config.ReadGround(War3Tables.Terrain());
        config.ReadCliffs(War3Tables.CliffTypes());
        Log.Info($"[TERRAIN] 地表 {config.GroundCount} 种，悬崖 {config.CliffCount} 种，"
            + $"腐地 {config.BlightTexturePath}");
        return config;
    }

    private void ReadGround(BinaryTable table)
    {
        foreach (int row in table.DataRows)
        {
            string id = table.GetCell(row, "tileID");
            if (string.IsNullOrWhiteSpace(id) || _ground.ContainsKey(id)) continue;
            _ground[id] = new GroundType(BlpPath(table.GetCell(row, "dir"), table.GetCell(row, "file")),
                table.GetCell(row, "comment") ?? id);
        }
    }

    private void ReadCliffs(BinaryTable table)
    {
        foreach (int row in table.DataRows)
        {
            string id = table.GetCell(row, "cliffID");
            if (string.IsNullOrWhiteSpace(id) || _cliffs.ContainsKey(id)) continue;
            string ground = table.GetCell(row, "groundTile");
            string upper = table.GetCell(row, "upperTile");
            _cliffs[id] = new CliffType(
                BlpPath(table.GetCell(row, "texDir"), table.GetCell(row, "texFile")),
                Trim(table.GetCell(row, "cliffModelDir")),
                Trim(table.GetCell(row, "rampModelDir")),
                string.IsNullOrWhiteSpace(ground) ? null : ground,
                string.IsNullOrWhiteSpace(upper) || upper.StartsWith('_') ? ground : upper);
        }
    }

    public GroundType? Ground(string tileId)
        => tileId != null && _ground.TryGetValue(tileId, out GroundType type) ? type : null;

    public CliffType? Cliff(string cliffId)
        => cliffId != null && _cliffs.TryGetValue(cliffId, out CliffType type) ? type : null;

    public War3WaterConfig? WaterFor(char tileset, Color baseColor)
    {
        War3WaterConfig? water = tileset == Tileset
            ? _water ??= War3WaterConfig.Load(Tileset)
            : War3WaterConfig.Load(tileset);
        if (water is not { } value || baseColor == Colors.White) return water;
        return value.WithBaseColor(baseColor);
    }

    public static string BlightPathFor(char tileset)
    {
        if (!GeneratedTexts.TryGet("UIWorldEditData", "TileSets." + char.ToUpperInvariant(tileset),
            out string line)) return DefaultBlightPath;
        string[] parts = line.Split(',');
        if (parts.Length < 2) return DefaultBlightPath;
        string path = parts[1].Trim().Replace('\\', '/');
        if (path.Length == 0) return DefaultBlightPath;
        return path.EndsWith(".blp", StringComparison.OrdinalIgnoreCase) ? path : path + ".blp";
    }

    private static string BlpPath(string directory, string file)
    {
        if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(file)) return null;
        return directory.Replace('\\', '/').TrimEnd('/') + "/" + file + ".blp";
    }

    private static string Trim(string value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
