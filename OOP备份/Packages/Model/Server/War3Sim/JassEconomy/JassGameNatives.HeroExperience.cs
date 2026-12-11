﻿using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly Dictionary<ItemTypeData, (string Text, float[] Values)> _heroXpFactorCache = new();
    readonly Dictionary<string, IReadOnlySet<string>> _requirementUnitTypesCache = new();
    readonly HashSet<string> _requirementVisitScratch = new();

    public float GetHeroTechnologyExperienceBonus(UnitLegacy receiver)
    {
        if (receiver == null || Objects == null) return 0;
        int heroes = MeleeHeroCount(receiver.PlayerId);
        if (heroes <= 0) return 0;
        UnitTypeData data = Objects.Get(receiver.TypeId);
        if (data == null) return 0;
        PlayerState player = Player(receiver.PlayerId);
        int groups = Math.Max(0, data.GetInt("Requirescount", 0, 0, 1));
        float bonus = 0;
        for (int index = 0; index < 9; index++)
        {
            int stage = groups == 0 ? 0 : Math.Min(index, groups - 1);
            string suffix = stage == 0 ? ""
                : stage.ToString(CultureInfo.InvariantCulture);
            string[] requirements = groups == 0
                ? Array.Empty<string>()
                : SplitObjectList(data.GetString("Requires" + suffix, ""));
            string[] amounts = SplitObjectList(data.GetString("Requiresamount" + suffix, ""));
            bool met = true;
            for (int i = 0; i < requirements.Length; i++)
            {
                int amount = amounts.Length > 0
                    && int.TryParse(amounts[Math.Min(i, amounts.Length - 1)], out int parsed)
                    ? parsed : 1;
                if (!MeetsRequirement(player, requirements[i], amount))
                {
                    met = false;
                    break;
                }
            }
            if (!met) break;
            ItemTypeData alias = Objects.GetItem("TWN"
                + (index + 1).ToString(CultureInfo.InvariantCulture));
            if (alias == null) continue;
            string text = alias.GetString("XPFactor", "");
            if (!_heroXpFactorCache.TryGetValue(alias, out var cached) || cached.Text != text)
            {
                float[] values = string.IsNullOrWhiteSpace(text) ? Array.Empty<float>()
                    : text.Split(',').Select(value =>
                        RuntimeConfigCache.ReadFloat(value, 0)).ToArray();
                cached = (text, values);
                _heroXpFactorCache[alias] = cached;
            }
            if (cached.Values.Length != 0)
                bonus = cached.Values[Math.Min(heroes, cached.Values.Length) - 1];
        }
        return bonus;
    }

    int MeleeHeroCount(int playerId)
    {
        int count = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (unit == null || !unit.Alive || unit.Removed) continue;
            if (unit.PlayerId != playerId || unit.IsIllusion) continue;
            if (IsHeroUnitId(FourCC(unit.TypeId))) count++;
        }
        return count;
    }

    bool MeetsRequirement(PlayerState buyer, string rawcode, int amount)
    {
        _requirementVisitScratch.Clear();
        return MeetsRequirement(buyer, rawcode, amount, _requirementVisitScratch);
    }

    bool MeetsRequirement(PlayerState buyer, string rawcode, int amount,
        HashSet<string> visiting)
    {
        if (string.IsNullOrWhiteSpace(rawcode)) return true;
        rawcode = rawcode.Trim();
        if (GetPlayerTechLevel(buyer.Number, rawcode) >= amount) return true;
        IReadOnlySet<string> acceptedUnits = RequirementUnitTypes(rawcode);
        int ownedUnits = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(buyer.Number))
            if (unit.Alive && !unit.Removed && unit.PlayerId == buyer.Number
                && acceptedUnits.Contains(unit.TypeId)
                && unit.GetAbility<ConstructionProgress>() == null)
                if (++ownedUnits >= amount) return true;
        if (!visiting.Add(rawcode)) return false;
        try
        {
            ItemTypeData alias = Objects?.GetItem(rawcode);
            foreach (string alternative in SplitObjectList(alias?.GetString("DependencyOr", "")))
                if (MeetsRequirement(buyer, alternative, amount, visiting)) return true;
            return false;
        }
        finally
        {
            visiting.Remove(rawcode);
        }
    }

    IReadOnlySet<string> RequirementUnitTypes(string rawcode)
    {
        if (_requirementUnitTypesCache.TryGetValue(rawcode, out var cached)) return cached;
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rawcode };
        var pending = new Queue<string>();
        pending.Enqueue(rawcode);
        while (pending.TryDequeue(out string current))
        {
            UnitTypeData data = Objects?.Get(current);
            foreach (string upgraded in SplitObjectList(data?.GetString("Upgrade", "") ?? ""))
                if (result.Add(upgraded)) pending.Enqueue(upgraded);
        }
        _requirementUnitTypesCache[rawcode] = result;
        return result;
    }
}