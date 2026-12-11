﻿using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly HashSet<int> _infiniteManaCheatPlayers = new();
    readonly Dictionary<int, float> _cheatConstructionSpeedMultipliers = new();

    public void CheatAddResources(int playerId, int gold, int lumber)
    {
        PlayerState player = Player(playerId);
        player.Gold += Math.Max(0, gold);
        player.Lumber += Math.Max(0, lumber);
    }

    public void CheatAddFoodCap(int playerId, int amount)
    {
        int increase = Math.Max(0, amount);
        PlayerState player = Player(playerId);
        player.States[4] = player.States.GetValueOrDefault(4) + increase;
        if (!player.States.ContainsKey(6)) player.States[6] = 100;
        player.States[6] += increase;
    }

    public float CheatSetConstructionSpeed(int playerId, float multiplier)
    {
        float value = Math.Max(1f, multiplier);
        float previous = _cheatConstructionSpeedMultipliers.GetValueOrDefault(playerId, 1f);
        _cheatConstructionSpeedMultipliers[playerId] = value;
        float durationFactor = previous / value;
        if (MathF.Abs(durationFactor - 1f) > .0001f)
            foreach (UnitLegacy unit in World.Units)
                if (!unit.Removed && unit.PlayerId == playerId)
                    unit.GetAbility<ConstructionProgress>()?.ScaleDuration(durationFactor);
        return value;
    }

    public float CheatConstructionSpeedMultiplier(int playerId)
        => _cheatConstructionSpeedMultipliers.GetValueOrDefault(playerId, 1f);

    public bool CheatLevelUpHero(UnitLegacy unit)
    {
        Hero hero = unit?.GetAbility<Hero>();
        if (hero == null || unit.Alive != true || hero.HeroLevel >= hero.MaximumLevel)
            return false;
        int previousLevel = hero.HeroLevel;
        SetHeroLevel(unit, previousLevel + 1, true);
        return hero.HeroLevel > previousLevel;
    }

    public bool CheatAddHeroAttributes(UnitLegacy unit, int amount)
    {
        Hero hero = unit?.GetAbility<Hero>();
        if (hero == null || unit.Alive != true || amount == 0) return false;
        hero.Str.Bonus += amount;
        hero.Agi.Bonus += amount;
        hero.Int.Bonus += amount;
        hero.Recalculate();
        return true;
    }

    public int CheatEnableInfiniteHeroMana(int playerId)
    {
        _infiniteManaCheatPlayers.Add(playerId);
        int affected = 0;
        foreach (UnitLegacy unit in World.Units)
        {
            if (unit.Removed || unit.PlayerId != playerId || !unit.IsHero) continue;
            unit.Mana = unit.MaxMana;
            affected++;
        }
        return affected;
    }

    internal void ApplyInfiniteHeroManaCheat()
    {
        if (_infiniteManaCheatPlayers.Count == 0) return;
        foreach (UnitLegacy unit in World.Units)
            if (!unit.Removed && unit.IsHero && _infiniteManaCheatPlayers.Contains(unit.PlayerId)
                && unit.Mana < unit.MaxMana)
                unit.Mana = unit.MaxMana;
    }

    public bool CheatGrantItem(UnitLegacy unit, string rawcode)
    {
        if (unit?.Alive != true || !unit.IsHero || string.IsNullOrWhiteSpace(rawcode)) return false;
        ItemRef item = CreateItemEntity(rawcode, unit.Pos);
        if (item == null) return false;
        if (TryAddInventoryItem(unit, item, -1, true)) return true;
        RemoveItemEntity(item);
        return false;
    }

    public UnitLegacy CheatCopyUnit(UnitLegacy source, int playerId, out string reason)
    {
        reason = "请先选中一个存活的单位。";
        if (source?.Alive != true || source.Removed) return null;
        float offset = Math.Max(64f, source.CollisionSize * 2f + 16f);
        Vec2 desired = source.Pos
            + new Vec2(MathF.Cos(source.Facing), MathF.Sin(source.Facing)) * offset;
        UnitLegacy copy = CheatSpawnUnit(playerId, source.TypeId, desired,
            source.GetAbility<Hero>()?.HeroLevel ?? 0);
        if (copy == null)
        {
            reason = "无法复制：单位类型不可用，或附近没有合法的放置位置。";
            return null;
        }
        copy.TypeLevel = source.TypeLevel;
        reason = null;
        return copy;
    }

    public UnitLegacy CheatSpawnUnit(int playerId, string rawcode, Vec2 desired, int heroLevel = 0)
    {
        UnitTypeData data = Objects?.Get(rawcode);
        if (data == null) return null;
        UnitLegacy unit = UnitFactory.Create(Objects, rawcode, playerId, desired, 0f,
            heroLevel: heroLevel, bind: World.BindCreatedUnit);
        if (unit == null) return null;
        Vec2 spawn = desired;
        bool placed = World.PathingMap == null
            || World.PathingMap.TryResolveSpawnPlacement(unit, desired, out spawn);
        if (!placed)
        {
            for (float radius = 64f; radius <= 512f && !placed; radius += 32f)
            {
                for (int attempt = 0; attempt < 16; attempt++)
                {
                    float angle = attempt / 16f * MathF.PI * 2f;
                    var candidate = new Vec2(desired.X + MathF.Cos(angle) * radius,
                        desired.Y + MathF.Sin(angle) * radius);
                    if (!World.PathingMap.TryResolveSpawnPlacement(unit, candidate, out spawn))
                        continue;
                    placed = true;
                    break;
                }
            }
        }
        if (!placed)
        {
            // 无寻路网格（Sim 探针/Runner）时退回地形可站立判定。
            placed = true;
            if (World.Terrain != null
                && !World.Terrain.IsPathable(desired.X, desired.Y, unit.MovementType, unit.CollisionSize))
            {
                placed = false;
                for (float radius = 64f; radius <= 512f && !placed; radius += 32f)
                {
                    for (int attempt = 0; attempt < 16; attempt++)
                    {
                        float angle = attempt / 16f * MathF.PI * 2f;
                        var candidate = new Vec2(desired.X + MathF.Cos(angle) * radius,
                            desired.Y + MathF.Sin(angle) * radius);
                        if (!World.Terrain.IsPathable(candidate.X, candidate.Y,
                            unit.MovementType, unit.CollisionSize)) continue;
                        spawn = candidate;
                        placed = true;
                        break;
                    }
                }
            }
        }
        if (!placed)
        {
            // 秘籍是调试工具：找不到可站立点时仍落在目标附近，避免按钮无声失败。
            spawn = desired;
            placed = true;
        }
        unit.Pos = spawn;
        World.Spawn(unit);
        if (unit.IsHero)
        {
            unit.Life = unit.MaxLife;
            unit.Mana = unit.MaxMana;
        }
        return unit;
    }
}