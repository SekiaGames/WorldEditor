
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    const int GameStateTimeOfDay = 2;

    double _timeOfDayScale = 1.0;
    bool _timeOfDaySuspended;

    public float GetFloatGameState(int stateId) => stateId == GameStateTimeOfDay
        ? (float)(World?.TimeOfDay ?? 0) : 0f;

    public void SetFloatGameState(int stateId, float value)
    {
        if (stateId == GameStateTimeOfDay) SetTimeOfDay(value);
    }

    public double GetTimeOfDay() => World?.TimeOfDay ?? 0;

    public void SetTimeOfDay(double value)
    {
        if (World != null) World.TimeOfDay = ((value % 24) + 24) % 24;
    }

    public double GetTimeOfDayScale() => _timeOfDayScale;

    public void SetTimeOfDayScale(double scale) => _timeOfDayScale = scale;

    public void SuspendTimeOfDay(bool suspended) => _timeOfDaySuspended = suspended;

    public void AddBlight(float x, float y, float radius) =>
        World?.Terrain?.SetBlightArea(x, y, radius, true);

    public void RemoveBlight(float x, float y, float radius) =>
        World?.Terrain?.SetBlightArea(x, y, radius, false);

    public bool IsPointBlighted(float x, float y) =>
        World?.Terrain != null
            && (World.Terrain.GetPathing(x, y) & PathingFlags.Blighted) != 0;

    public int GetTerrainType(float x, float y) => World?.Terrain?.GetTerrainType(x, y) ?? 0;

    public int GetTerrainVariance(float x, float y) =>
        World?.Terrain?.GetTerrainVariation(x, y) ?? 0;

    public bool IsTerrainPathable(float x, float y, int type)
    {
        if (World?.Terrain == null) return true;
        uint mask = type switch
        {
            0 => 0xff, 1 => 2, 2 => 4, 3 => 8, 4 => 0x10, 5 => 0x20, 6 => 0x40, 7 => 0x80,
            _ => 0u,
        };
        TerrainGrid terrain = World.Terrain;
        return !terrain.IsNativePathable(terrain.CellX(x), terrain.CellY(y), mask << 24);
    }

    public void SetTerrainPathable(float x, float y, int type, bool pathable) =>
        World?.Terrain?.SetPathable(x, y, type, pathable);

    public bool IsPointVisibleToPlayer(int playerId, float x, float y)
    {
        War3FogOfWar fog = World?.FogOfWar;
        return fog == null || fog.IsVisibleToPlayer(playerId, x, y);
    }

    public bool IsFogEnabled() => World?.FogOfWar?.FogEnabled ?? false;

    public bool IsFogMaskEnabled() =>
        World?.FogOfWar?.MaskedAreasPartiallyVisible ?? false;
}