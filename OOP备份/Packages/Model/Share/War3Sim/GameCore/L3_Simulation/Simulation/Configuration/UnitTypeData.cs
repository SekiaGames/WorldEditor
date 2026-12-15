using System.Collections.Generic;

namespace ET.OpenWC3.Game;

public sealed class UnitTypeData : War3TypeData
{
    public float GetFloat(string field, float fallback)
        => Fields.TryGetValue(field, out string v)
            ? RuntimeObjectNumbers.ReadFloat(v, fallback) : fallback;

    public int GetInt(string field, int fallback)
        => Fields.TryGetValue(field, out string v)
            ? RuntimeObjectNumbers.ReadInt(v, fallback) : fallback;

    public string SoundSet =>
        Fields.TryGetValue("usnd", out string v) && !string.IsNullOrWhiteSpace(v) ? v
        : Fields.TryGetValue("unitSound", out string v2) ? v2 : null;

    public string ArmorType
    {
        get
        {
            if (Fields.TryGetValue("uarm", out string v) && !string.IsNullOrWhiteSpace(v) && v != "_") return v;
            if (Fields.TryGetValue("armor", out string v2) && !string.IsNullOrWhiteSpace(v2) && v2 != "_") return v2;
            return null;
        }
    }

    public string MovementSoundLabel =>
        Fields.TryGetValue("movementSoundLabel", out string v) && !string.IsNullOrWhiteSpace(v) && v != "_" ? v : null;

    public string BuildingSoundLabel =>
        Fields.TryGetValue("buildingSoundLabel", out string v) && !string.IsNullOrWhiteSpace(v) && v != "_" ? v : null;
}
