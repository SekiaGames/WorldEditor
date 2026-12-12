﻿using System;
using System.Collections.Generic;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public int GetPlayerTechLevel(int playerId, string rawcode) =>
        Player(playerId).Tech.GetValueOrDefault(JassFourCc.FourCC(rawcode));

    public int GetPlayerTechLevel(int playerId, int techId) =>
        Player(playerId).Tech.GetValueOrDefault(techId);

    public void SetPlayerTechLevel(int playerId, int techId, int level)
    {
        PlayerState player = Player(playerId);
        int previous = player.Tech.GetValueOrDefault(techId);
        level = Math.Max(0, level);
        player.Tech[techId] = level;
        if (previous <= 0 && level > 0)
            ApplyUnitAvailabilityTransforms(player, this.Rawcode(techId));
        foreach (UnitLegacy unit in World.Units.Where(unit => !unit.Removed && unit.PlayerId == player.Id))
        {
            RefreshUnitTechAbilities(unit, player);
            RefreshUnitTechEffects(unit, player);
        }
    }

    public void RefreshUnitTech(UnitLegacy unit) =>
        RefreshUnitTechEffects(unit, Player(unit.PlayerId));

    public bool IsPlayerAbilityAvailable(int playerId, int abilityId) =>
        Player(playerId).AbilityAvailable.GetValueOrDefault(abilityId, true);

    public void RefreshAbilityAvailability(Ability ability, PlayerState player)
    {
        if (ability is Buff || ability.Rawcode.Length != 4) return;
        if (IsPlayerAbilityAvailable(player.Number, JassFourCc.FourCC(ability.Rawcode)))
            ability.Enable(AbilityDisableType.PlayerAvailability);
        else
            ability.Disable(AbilityDisableType.PlayerAvailability);
    }

    public void RefreshUnitTechAbilities(UnitLegacy unit, PlayerState player)
    {
        if (unit == null || player == null) return;
        foreach (Ability ability in unit.Abilities.Snapshot())
        {
            RefreshAbilityAvailability(ability, player);
            if (ability.ObjectData is not War3TypeData data
                || string.IsNullOrWhiteSpace(data.GetString("Requires", ""))) continue;
            ability.SetTechTreeLocked(data.GetInt("checkDep", 0, 0, 1) != 0
                && !MeetsStockRequirements(player, data));
        }
    }

    public void RefreshUnitTechEffects(UnitLegacy unit, PlayerState player)
    {
        UnitTypeData unitData = Objects?.Get(unit?.TypeId);
        if (unitData == null || player == null) return;
        if (unit.GetAbility("Ault") != null)
            unit.Stats.SightRadiusNight = unitData.GetFloat("nsight", 0, 0, unit.Stats.SightRadiusNight);
        float oldMaxLife = unit.MaxLife, oldMaxMana = unit.MaxMana;
        unit.Stats.TechMaxLifeBonus = 0;
        unit.Stats.TechArmorBonus = 0;
        unit.Stats.TechSpeedBonus = 0;
        unit.Stats.TechDamageBonus = 0;
        unit.Stats.TechDamageMulBonus = 0;
        unit.Stats.TechAttackRangeBonus = 0;
        unit.Stats.TechAttackSpeedBonusPct = 0;
        unit.Health.TechMaxManaBonus = 0;
        unit.Health.TechMaxManaMul = 0;
        unit.Health.TechLifeRegenBonus = 0;
        unit.Health.TechManaRegenBonus = 0;
        foreach (RuntimeRaiseDeadAbility raise in unit.Abilities.OfType<RuntimeRaiseDeadAbility>())
            raise.TechDurationBonus = 0;
        War3UnitBridge.WriteAbilityNumber(unit, "Aspi", 0, "SpikeTechBonus", 0f);
        War3UnitBridge.WriteAbilityFlag(unit, "Arbr", "PersistentTargetArt", false);
        for (int weaponIndex = 0; weaponIndex < unit.WeaponList.Count; weaponIndex++)
        {
            ref Weapon weapon = ref unit.WeaponAt(weaponIndex);
            weapon.TechRangeBonus = 0;
            weapon.TechSpillDistanceBonus = 0;
            weapon.TechBounceCountBonus = 0;
            weapon.Enabled = (unitData.GetInt("weapsOn", 0, 0, 0) & (1 << (weapon.Slot - 1))) != 0;
        }
        foreach (RuntimeCommandAuraAbility aura in unit.Abilities.OfType<RuntimeCommandAuraAbility>())
            aura.SetTechDamageFactorBonus(0);
        foreach (string rawcode in SplitObjectList(unitData.GetString("upgrades", "")))
        {
            UpgradeTypeData upgrade = Objects.GetUpgrade(rawcode);
            int level = player.Tech.GetValueOrDefault(JassFourCc.FourCC(rawcode));
            if (upgrade == null) continue;
            for (int index = 1; index <= 4; index++)
            {
                string effect = upgrade.GetString($"effect{index}", "").ToLowerInvariant();
                if (level <= 0 && effect != "rlev") continue;
                float value = level > 0 ? UpgradeEffectValue(upgrade, index, level) : 0;
                switch (effect)
                {
                    case "ratc":
                        for (int weaponIndex = 0; weaponIndex < unit.WeaponList.Count; weaponIndex++)
                            unit.WeaponAt(weaponIndex).TechBounceCountBonus += (int)value;
                        break;
                    case "rasd":
                        for (int weaponIndex = 0; weaponIndex < unit.WeaponList.Count; weaponIndex++)
                            unit.WeaponAt(weaponIndex).TechSpillDistanceBonus += value;
                        break;
                    case "renw":
                        for (int weaponIndex = 0; weaponIndex < unit.WeaponList.Count; weaponIndex++)
                        {
                            ref Weapon weapon = ref unit.WeaponAt(weaponIndex);
                            weapon.Enabled = ((int)value & (1 << (weapon.Slot - 1))) != 0;
                        }
                        break;
                    case "ratd":
                        unit.Stats.TechDamageBonus += value;
                        break;
                    case "ratx":
                        unit.Stats.TechDamageMulBonus += Pct(value);
                        break;
                    case "rarm":
                        unit.Stats.TechArmorBonus += upgrade.GetString($"base{index}", "") == "-"
                            ? unitData.GetFloat("defUp", 0, 0, 0) * level : value;
                        break;
                    case "rhpx":
                        unit.Stats.TechMaxLifeBonus += value;
                        break;
                    case "rhpo":
                        unit.Stats.TechMaxLifeBonus += unit.MaxLifeBase * Pct(value);
                        break;
                    case "rmvx":
                        unit.Stats.TechSpeedBonus += value;
                        break;
                    case "rmnx":
                    case "rman":
                        unit.Health.TechMaxManaBonus += value;
                        break;
                    case "rmap":
                        unit.Health.TechMaxManaMul += Pct(value);
                        break;
                    case "rmnr":
                        unit.Health.TechManaRegenBonus += value;
                        break;
                    case "rhpr":
                        unit.Health.TechLifeRegenBonus += value;
                        break;
                    case "ratr":
                        unit.Stats.TechAttackRangeBonus += value;
                        for (int weaponIndex = 0; weaponIndex < unit.WeaponList.Count; weaponIndex++) unit.WeaponAt(weaponIndex).TechRangeBonus += value;
                        break;
                    case "rats":
                        unit.Stats.TechAttackSpeedBonusPct += Pct(value);
                        break;
                    case "rauv":
                        unit.Stats.SightRadiusNight = unit.Stats.SightRadius;
                        break;
                    case "rart":
                        if (value > 0 && unit.IsBuilding) unit.DefenseType = DefenseType.Fort;
                        War3UnitBridge.WriteAbilityFlag(unit, "Arbr", "PersistentTargetArt", value > 0);
                        break;
                    case "rlev":
                        string abilityRawcode = upgrade.GetString($"code{index}", "");
                        Ability ability = unit.GetAbility(abilityRawcode);
                        if (ability != null)
                            ability.SetLevel(Math.Max(1, 1 + (int)value),
                                Math.Max(1, ability.ObjectData?.GetInt("levels", 0, 0, 1) ?? 1));
                        break;
                    case "rspi":
                        War3UnitBridge.WriteAbilityNumber(unit, "Aspi", 0, "SpikeTechBonus",
                            (War3UnitBridge.ReadAbilityNumber(unit, "Aspi", 0, "SpikeTechBonus") ?? 0f) + value);
                        break;
                    case "rrai":
                        foreach (RuntimeRaiseDeadAbility raise in unit.Abilities
                            .OfType<RuntimeRaiseDeadAbility>().Where(raise => raise.SupportsAutoCast))
                            raise.TechDurationBonus += value;
                        break;
                    case "raud":
                        string auraRawcode = upgrade.GetString($"code{index}", "");
                        if (unit.GetAbility(auraRawcode) is RuntimeCommandAuraAbility aura)
                            aura.SetTechDamageFactorBonus(aura.TechDamageFactorBonus + value);
                        break;
                }
            }
        }
        foreach (RuntimeGrabTreeBuff grabTree in unit.Abilities.OfType<RuntimeGrabTreeBuff>())
            grabTree.ReapplyAfterTechRefresh();
        foreach (RuntimeRoarBuff roar in unit.Abilities.OfType<RuntimeRoarBuff>())
            roar.ReapplyDamageBonuses();
        if (unit.GetAbility("Ault") is { IsTechTreeLocked: false })
            unit.Stats.SightRadiusNight = unit.Stats.SightRadius;
        if (unit.MaxLife > oldMaxLife)
            unit.Life = Math.Min(unit.MaxLife, unit.Life + unit.MaxLife - oldMaxLife);
        else
            unit.Life = Math.Min(unit.Life, unit.MaxLife);
        if (unit.MaxMana > oldMaxMana)
            unit.Mana = Math.Min(unit.MaxMana, unit.Mana + unit.MaxMana - oldMaxMana);
        else
            unit.Mana = Math.Min(unit.Mana, unit.MaxMana);
    }

    static float UpgradeEffectValue(UpgradeTypeData data, int index, int level)
    {
        float baseValue = data.GetFloat($"base{index}", 0, 0, 0);
        float modifier = data.GetFloat($"mod{index}", 0, 0, 0);
        return baseValue + modifier * Math.Max(0, level - 1);
    }

    static float Pct(float value) => value > 1f ? value / 100f : value;

    void ApplyUnitAvailabilityTransforms(PlayerState player, string upgradeRawcode)
    {
        UpgradeTypeData data = Objects?.GetUpgrade(upgradeRawcode);
        if (data == null) return;
        var oldCodes = new List<string>();
        var newCodes = new List<string>();
        for (int index = 1; index <= 4; index++)
        {
            if (!data.GetString($"effect{index}", "").Equals("rtma", StringComparison.OrdinalIgnoreCase))
                continue;
            string code = data.GetString($"code{index}", "");
            int direction = data.GetInt($"base{index}", 0, 0, 0);
            if (code.Length < 4) continue;
            int typeId = JassFourCc.FourCC(code[..4]);
            int maximum = player.TechMaxAllowed.GetValueOrDefault(typeId, -1) + direction;
            if (maximum < 0) player.TechMaxAllowed.Remove(typeId);
            else player.TechMaxAllowed[typeId] = maximum;
            if (direction > 0) oldCodes.Add(code[..4]);
            else if (direction < 0) newCodes.Add(code[..4]);
        }
        for (int index = 0; index < Math.Min(oldCodes.Count, newCodes.Count); index++)
            foreach (UnitLegacy unit in World.Units.Where(unit => !unit.Removed && unit.PlayerId == player.Id
                && string.Equals(unit.TypeId, oldCodes[index], StringComparison.OrdinalIgnoreCase)).ToArray())
                ApplyUnitTypeReplacement(unit, newCodes[index]);
    }

    void ApplyUnitTypeReplacement(UnitLegacy unit, string targetRawcode)
    {
        UnitLegacy template = UnitFactory.Create(Objects, targetRawcode, unit.Team, unit.Pos, unit.Facing, bind: World.BindCreatedUnit);
        float lifeRatio = unit.MaxLife > 0 ? unit.Life / unit.MaxLife : 1f;
        float manaRatio = unit.MaxMana > 0 ? unit.Mana / unit.MaxMana : 1f;
        var templateRawcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Ability templateAbility in template.Abilities.Snapshot())
            if (!string.IsNullOrWhiteSpace(templateAbility.Rawcode))
                templateRawcodes.Add(templateAbility.Rawcode);
        foreach (Ability existing in unit.Abilities.Snapshot())
        {
            if (string.IsNullOrWhiteSpace(existing.Rawcode)
                || templateRawcodes.Contains(existing.Rawcode)) continue;
            if (existing is CAbilityAttack or RuntimeProductionQueueAbility
                or Hero or ConstructionProgress) continue;
            if (existing is Buff) continue;
            unit.RemoveAbility(existing);
        }
        unit.ApplyUnitTypeTemplate(template);
        foreach (Ability ability in template.Abilities.Snapshot())
        {
            if (string.IsNullOrWhiteSpace(ability.Rawcode)
                || unit.Abilities.Get(ability.Rawcode) != null) continue;
            template.RemoveAbility(ability);
            unit.AddAbilityAndInitialize(ability);
        }
        unit.Life = Math.Clamp(unit.MaxLife * lifeRatio, 0, unit.MaxLife);
        unit.Mana = Math.Clamp(unit.MaxMana * manaRatio, 0, unit.MaxMana);
    }
}