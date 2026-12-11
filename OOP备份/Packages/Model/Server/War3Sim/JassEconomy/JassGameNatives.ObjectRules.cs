using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public float ClockScale = 1f;

    UnitTypeData UnitObjectData(string rawcode) =>
        string.IsNullOrEmpty(rawcode) ? null : Objects?.Get(rawcode);

    UpgradeTypeData UpgradeObjectData(string rawcode) =>
        string.IsNullOrEmpty(rawcode) ? null : Objects?.GetUpgrade(rawcode);

    int UnitFieldInt(string rawcode, string field, int fallback) =>
        UnitObjectData(rawcode)?.GetInt(field, 0, 0, fallback) ?? fallback;

    float UnitFieldFloat(string rawcode, string field, float fallback) =>
        UnitObjectData(rawcode)?.GetFloat(field, 0, 0, fallback) ?? fallback;

    public bool UnitIsBuilding(string rawcode) => UnitFieldInt(rawcode, "isbldg", 0) != 0;

    public int UnitFoodMade(string rawcode) => Math.Max(0, UnitFieldInt(rawcode, "fmade", 0));

    public int UnitFoodUsed(string rawcode) => Math.Max(0, UnitFieldInt(rawcode, "fused", 0));

    public int UnitGoldCost(string rawcode) => Math.Max(0, UnitFieldInt(rawcode, "goldcost", 0));

    public int UnitLumberCost(string rawcode) => Math.Max(0, UnitFieldInt(rawcode, "lumbercost", 0));

    public int UnitRepairGoldCost(string rawcode) => Math.Max(0, UnitFieldInt(rawcode, "goldRep", 0));

    public int UnitRepairLumberCost(string rawcode) => Math.Max(0, UnitFieldInt(rawcode, "lumberRep", 0));

    public int UnitPointValue(string rawcode) => UnitFieldInt(rawcode, "points", 0);

    public bool UnitConsumesMine(string rawcode) => rawcode is { Length: 4 }
        && (rawcode.Equals("ugol", StringComparison.OrdinalIgnoreCase)
            || rawcode.Equals("egol", StringComparison.OrdinalIgnoreCase));

    public float UnitFootprintRadius(string rawcode) =>
        FootprintCells(UnitObjectData(rawcode)?.GetString("pathTex", ""), 2) * 32f * 0.5f;

    public float UnitBuildTime(string rawcode) => UnitIsBuilding(rawcode)
        ? ScaledRuleSeconds(UnitFieldFloat(rawcode, "bldtm", 30f), LauncherTuning.BuildSecondsScale)
        : ScaledRuleSeconds(UnitFieldFloat(rawcode, "reptm", 15f), LauncherTuning.TrainSecondsScale);

    public float UnitRepairSeconds(string rawcode) =>
        ScaledRuleSeconds(UnitFieldFloat(rawcode, "reptm", 15f), LauncherTuning.TrainSecondsScale);

    float ScaledRuleSeconds(float seconds, float scale) => seconds * scale * ClockScale;

    public bool UnitTrains(string producerTypeId, string rawcode) =>
        ObjectListContains(UnitObjectData(producerTypeId), "Trains", rawcode);

    public bool UnitBuilds(string workerTypeId, string rawcode) =>
        ObjectListContains(UnitObjectData(workerTypeId), "Builds", rawcode);

    public bool UnitResearches(string buildingTypeId, string upgradeId) =>
        ObjectListContains(UnitObjectData(buildingTypeId), "Researches", upgradeId);

    public bool UnitUpgradeTargets(string buildingTypeId, string targetRawcode) =>
        ObjectListContains(UnitObjectData(buildingTypeId), "Upgrade", targetRawcode);

    public string[] UnitRequirements(string rawcode) => RequirementList(UnitObjectData(rawcode), "Requires");

    public string[] UpgradeRequirements(string upgradeId) => RequirementList(UpgradeObjectData(upgradeId), "Requires");

    public int UpgradeMaxLevel(string upgradeId) =>
        UpgradeObjectData(upgradeId)?.GetInt("maxlevel", 0, 0, 1) ?? 1;

    public int UpgradeGoldCost(string upgradeId, int level) =>
        UpgradeScalar(upgradeId, "goldbase") + UpgradeScalar(upgradeId, "goldmod") * Math.Max(0, level - 1);

    public int UpgradeLumberCost(string upgradeId, int level) =>
        UpgradeScalar(upgradeId, "lumberbase") + UpgradeScalar(upgradeId, "lumbermod") * Math.Max(0, level - 1);

    public float UpgradeSeconds(string upgradeId, int level) =>
        ScaledRuleSeconds(Math.Max(1f, UpgradeFloat(upgradeId, "timebase", 30f)
            + UpgradeFloat(upgradeId, "timemod", 0f) * Math.Max(0, level - 1)),
            LauncherTuning.TrainSecondsScale);

    int UpgradeScalar(string upgradeId, string field) =>
        Math.Max(0, UpgradeObjectData(upgradeId)?.GetInt(field, 0, 0, 0) ?? 0);

    float UpgradeFloat(string upgradeId, string field, float fallback) =>
        UpgradeObjectData(upgradeId)?.GetFloat(field, 0, 0, fallback) ?? fallback;

    static bool ObjectListContains(War3TypeData data, string field, string rawcode)
    {
        if (data == null || string.IsNullOrEmpty(rawcode)) return false;
        foreach (string item in ObjectList(data, field))
            if (string.Equals(item, rawcode, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static string[] RequirementList(War3TypeData data, string field)
    {
        if (data == null) return Array.Empty<string>();
        var list = new List<string>(ObjectList(data, field));
        for (int slot = 1; slot <= 12; slot++)
        {
            foreach (string extra in ObjectList(data, field + slot))
                if (!list.Contains(extra)) list.Add(extra);
        }
        return list.ToArray();
    }

    static IEnumerable<string> ObjectList(War3TypeData data, string field)
    {
        string csv = data?.GetString(field, "");
        if (string.IsNullOrWhiteSpace(csv)) yield break;
        foreach (string part in csv.Split(',', StringSplitOptions.TrimEntries))
        {
            if (part.Length == 0 || part == "_") continue;
            yield return part;
        }
    }

    static int FootprintCells(string pathTexture, int fallback)
    {
        if (string.IsNullOrWhiteSpace(pathTexture)) return fallback;
        string name = pathTexture.Replace('\\', '/');
        int slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        int separator = name.IndexOf('x');
        if (separator <= 0) return fallback;
        int start = separator - 1;
        while (start >= 0 && char.IsDigit(name[start])) start--;
        if (!int.TryParse(name[(start + 1)..separator], out int cells)) return fallback;
        return cells > 0 ? cells : fallback;
    }
}
