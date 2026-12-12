using System;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public static float UnitState(UnitLegacy unit, int state)
    {
        if (unit is not { Removed: false }) return 0;
        return state switch
        {
            0 => unit.Life,
            1 => unit.MaxLife,
            2 => unit.Mana,
            3 => unit.MaxMana,
            _ => 0,
        };
    }

    public static void SetUnitState(UnitLegacy unit, int state, float value)
    {
        if (float.IsNaN(value)) value = 0;
        if (unit == null) return;
        switch (state)
        {
            case 0:
                unit.Life = Math.Clamp(value, 0, unit.MaxLife);
                if (unit.Life <= 0 && unit.Alive && unit.World != null)
                    unit.Death.ResolveLifeDepleted(null);
                break;
            case 1:
                unit.MaxLifeBase = Math.Max(1, value - unit.MaxLifeBonus);
                break;
            case 2:
                unit.Mana = Math.Clamp(value, 0, unit.MaxMana);
                break;
            case 3:
                unit.MaxManaBase = Math.Max(0, value - unit.MaxManaBonus);
                break;
        }
    }

    public static bool IsUnitType(UnitLegacy unit, int type)
    {
        if (unit == null || unit.HasRemovedUnitType(type)) return false;
        if (unit.HasAddedUnitType(type)) return true;
        return type switch
        {
            0 => unit.IsHero,
            1 => !unit.Alive,
            2 => unit.IsBuilding,
            3 => unit.MovementType == MovementType.Fly,
            4 => unit.MovementType != MovementType.Fly,
            5 => HasEnabledWeaponTarget(unit, TargetFlags.Air),
            6 => HasEnabledWeaponTarget(unit, TargetFlags.Ground),
            7 => unit.CanAttack && unit.AttackRange <= 128,
            8 => unit.CanAttack && unit.AttackRange > 128,
            9 => unit.Identity.Is(Classification.Giant),
            10 => unit.Identity.Is(Classification.Summoned),
            11 => unit.Stunned,
            14 => unit.Identity.Is(Classification.Undead),
            15 => unit.Identity.Is(Classification.Mechanical),
            16 => unit.Identity.Is(Classification.Peon),
            17 => unit.Identity.Is(Classification.Sapper),
            18 => unit.Identity.Is(Classification.TownHall),
            19 => unit.Identity.Is(Classification.Ancient),
            20 => unit.Identity.Is(Classification.Tauren),
            23 => unit.State.Sleeping,
            25 => unit.Ethereal,
            _ => false,
        };
    }

    static bool HasEnabledWeaponTarget(UnitLegacy unit, TargetFlags target)
    {
        foreach (Weapon weapon in unit.WeaponList)
            if (weapon.IsEnabledFor(unit) && weapon.Targets.HasFlag(target)) return true;
        return false;
    }

    public static bool IsHeroUnitId(int typeId)
    {
        uint leading = (uint)typeId >> 24;
        return leading is >= (uint)'A' and <= (uint)'Z';
    }

    public static int ApplyMeleeFirstHeroCost(int typeId, int cost, bool heroCommitted) =>
        IsHeroUnitId(typeId) && !heroCommitted ? 0 : cost;

    public static bool AddUnitType(UnitLegacy unit, int type)
    {
        bool changed = unit.RemovedUnitTypes.Remove(type) | unit.AddedUnitTypes.Add(type);
        SetClassification(unit, type, true);
        return changed;
    }

    public static bool RemoveUnitType(UnitLegacy unit, int type)
    {
        bool changed = unit.AddedUnitTypes.Remove(type) | unit.RemovedUnitTypes.Add(type);
        SetClassification(unit, type, false);
        return changed;
    }

    static void SetClassification(UnitLegacy unit, int type, bool enabled)
    {
        Classification classification = type switch
        {
            0 => Classification.Hero,
            14 => Classification.Undead,
            15 => Classification.Mechanical,
            16 => Classification.Peon,
            19 => Classification.Ancient,
            _ => Classification.None,
        };
        if (classification == Classification.None) return;
        if (enabled) unit.Identity.Classifications |= classification;
        else unit.Identity.Classifications &= ~classification;
    }

    

    public int GetUnitPointValue(UnitLegacy unit) => this.UnitPointValue(unit?.TypeId ?? "");

    public int GetUnitPointValueByType(int typeId) => this.UnitPointValue(this.Rawcode(typeId));

    static bool ScriptHeroType(UnitLegacy unit) => unit != null && !unit.Removed && !unit.IsIllusion
        && unit.TypeId is { Length: > 0 } && unit.TypeId[0] is >= 'A' and <= 'Z';

    public static int ScriptUnitLevel(UnitLegacy unit)
    {
        if (unit == null || unit.Removed) return 0;
        if (ScriptHeroType(unit) && unit.GetAbility<Hero>() is { } hero) return hero.HeroLevel;
        var config = unit.World?.GameplayConfig ?? War3GameplayConfig.Default;
        int maximum = ScriptHeroType(unit) ? config.MaxHeroLevel : config.MaxUnitLevel;
        return unit.TypeLevel > 0 ? Math.Min(unit.TypeLevel, maximum) : 0;
    }

    public static int ScriptHeroLevel(UnitLegacy unit) =>
        ScriptHeroType(unit) ? ScriptUnitLevel(unit) : 0;

    public static int ScriptHeroXp(UnitLegacy unit) =>
        ScriptHeroType(unit) ? unit.GetAbility<Hero>()?.Xp ?? 0 : 0;

    public static Hero ScriptHero(UnitLegacy unit) =>
        unit != null && !unit.IsIllusion ? unit.GetAbility<Hero>() : null;

    public int GetUnitLevel(UnitLegacy unit) => ScriptUnitLevel(unit);

    public int GetHeroLevel(UnitLegacy unit) => ScriptHeroLevel(unit);

    public int GetHeroXP(UnitLegacy unit) => ScriptHeroXp(unit);

    public int GetHeroSkillPoints(UnitLegacy unit) => ScriptHero(unit)?.SkillPoints ?? 0;

    public bool UnitModifySkillPoints(UnitLegacy unit, int points) =>
        ScriptHero(unit)?.ModifySkillPoints(points) == true;

    public void SuspendHeroXP(UnitLegacy unit, bool suspended)
    {
        Hero hero = ScriptHero(unit);
        if (hero != null) hero.XpSuspended = suspended;
    }

    public int GetHeroStr(UnitLegacy unit, bool includeBonuses) =>
        HeroStatValue(unit, hero => hero.Str, includeBonuses);

    public int GetHeroAgi(UnitLegacy unit, bool includeBonuses) =>
        HeroStatValue(unit, hero => hero.Agi, includeBonuses);

    public int GetHeroInt(UnitLegacy unit, bool includeBonuses) =>
        HeroStatValue(unit, hero => hero.Int, includeBonuses);

    public void SetHeroStr(UnitLegacy unit, int value, bool permanent) =>
        SetHeroStat(unit, 0, value, permanent);

    public void SetHeroAgi(UnitLegacy unit, int value, bool permanent) =>
        SetHeroStat(unit, 1, value, permanent);

    public void SetHeroInt(UnitLegacy unit, int value, bool permanent) =>
        SetHeroStat(unit, 2, value, permanent);

    public void AddHeroXP(UnitLegacy unit, int xp, bool showEyeCandy) =>
        ScriptHero(unit)?.AddScriptXp(xp, suppressVisual: !showEyeCandy);

    public void SetHeroXP(UnitLegacy unit, int xp, bool showEyeCandy)
    {
        Hero hero = ScriptHero(unit);
        if (hero == null) return;
        int target = Math.Max(0, xp);
        long delta = (long)target - hero.Xp;
        if (delta > 0)
            hero.ApplyHeroExperienceDelta(
                delta > int.MaxValue ? int.MaxValue : (int)delta, !showEyeCandy);
    }

    public void SetHeroLevel(UnitLegacy unit, int level, bool showEyeCandy)
    {
        Hero hero = ScriptHero(unit);
        if (hero == null) return;
        int cap = Math.Max(1, hero.MaximumLevel);
        level = Math.Clamp(level, 1, cap);
        if (level < hero.HeroLevel) return;
        long target = (hero.Owner?.World?.GameplayConfig ?? War3GameplayConfig.Default)
            .XpToReach(level);
        long delta = target - hero.Xp;
        if (delta > 0)
            hero.ApplyHeroExperienceDelta(
                delta > int.MaxValue ? int.MaxValue : (int)delta, !showEyeCandy);
    }

    public void SelectHeroSkill(UnitLegacy unit, int rawcode) => SelectHeroSkill(unit, this.Rawcode(rawcode));

    public void SelectHeroSkill(UnitLegacy unit, string rawcode)
    {
        Ability skill = unit?.Abilities.Get(rawcode);
        if (skill != null) unit.Abilities.Get<Hero>()?.LearnSkill(skill);
    }

    public bool ReviveHero(UnitLegacy unit, Vec2 position, bool showEffects) =>
        ScriptHero(unit)?.ForceRevive(position, showEffects) == true;

    static int HeroStatValue(UnitLegacy unit, Func<Hero, HeroStat> select, bool includeBonuses)
    {
        if (unit == null) return 0;
        Hero hero = ScriptHero(unit);
        if (hero == null) return 0;
        HeroStat stat = select(hero);
        return includeBonuses ? stat.Current : stat.CurrentBase;
    }

    static void SetHeroStat(UnitLegacy unit, int which, int value, bool permanent)
    {
        if (unit == null) return;
        Hero hero = ScriptHero(unit);
        if (hero == null) return;
        HeroStat stat = which switch { 0 => hero.Str, 1 => hero.Agi, _ => hero.Int };
        if (permanent) stat.Base += value - stat.CurrentBase;
        else stat.Bonus += value - stat.Current;
        switch (which) { case 0: hero.Str = stat; break; case 1: hero.Agi = stat; break; default: hero.Int = stat; break; }
        hero.Recalculate();
    }

    static bool MatchesBuff(Buff buff, bool positive, bool negative, bool magic,
        bool physical, bool timedLife, bool aura, bool autoDispel)
    {
        if (buff.Positive ? !positive : !negative) return false;
        if (!magic && !physical && !timedLife && !aura && !autoDispel) return true;
        return magic && buff.Magic || physical && buff.Physical || timedLife && buff.TimedLife
            || aura && buff.Aura || autoDispel && buff.AutoDispel;
    }

    static bool HasImplicitTimedLife(UnitLegacy unit)
    {
        if (unit.TimedLifeRemaining < 0f) return false;
        var abilities = unit.Abilities.Items;
        for (int i = 0; i < abilities.Count; i++)
            if (abilities[i] is Buff buff && buff.TimedLife) return true;
        return false;
    }

    public static int CountBuffs(UnitLegacy unit, bool positive, bool negative, bool magic,
        bool physical, bool timedLife, bool aura, bool autoDispel)
    {
        var buffItems = unit.Abilities.Items;
        int count = 0;
        for (int i = 0; i < buffItems.Count; i++)
            if (buffItems[i] is Buff buff && MatchesBuff(buff, positive, negative,
                magic, physical, timedLife, aura, autoDispel)) count++;
        if (timedLife && positive && HasImplicitTimedLife(unit)) count++;
        return count;
    }

    public static void RemoveBuffs(UnitLegacy unit, bool positive, bool negative, bool magic,
        bool physical, bool timedLife, bool aura, bool autoDispel)
    {
        var removeScratch = unit.Abilities.Items;
        for (int i = 0; i < removeScratch.Count;)
        {
            if (removeScratch[i] is Buff buff && MatchesBuff(buff, positive,
                negative, magic, physical, timedLife, aura, autoDispel))
                unit.Abilities.Remove(buff);
            else i++;
        }
        if (timedLife && positive && HasImplicitTimedLife(unit))
            unit.TimedLifeRemaining = -1f;
    }

    static void SyncHeroLevel(Hero hero)
    {
        int level = 1;
        while (level < hero.MaximumLevel
            && hero.Xp >= (hero.Owner?.World?.GameplayConfig ?? War3GameplayConfig.Default)
                .XpToReach(level + 1)) level++;
        SetScriptHeroLevel(hero, level);
    }

    internal static void FireHeroLevel(Hero hero, int previousLevel, bool suppressVisual = false)
    {
        if (hero.HeroLevel == previousLevel || hero.Owner?.World == null) return;
        EventBus.Fire(hero.Owner.World, new EventContext
        {
            Event = GameEvent.HeroLevel,
            Source = hero.Owner,
            Target = hero.Owner,
            TriggerUnit = hero.Owner,
            SuppressLevelUpVisual = suppressVisual,
        });
    }

    internal static void SetScriptHeroLevel(Hero hero, int level)
    {
        hero.SkillPoints = Math.Max(0, hero.SkillPoints + level - hero.HeroLevel);
        hero.HeroLevel = level;
        hero.Recalculate();
    }

    public static int SetAbilityLevel(UnitLegacy unit, string rawcode, int level)
    {
        Ability ability = unit?.Abilities.Get(rawcode);
        if (ability == null) return 0;
        ability.SetLevel(Math.Clamp(level, 0, ability.MaxLevel), ability.MaxLevel);
        return ability.Level;
    }

    public static int ChangeAbilityLevel(UnitLegacy unit, string rawcode, int delta)
    {
        Ability ability = unit?.Abilities.Get(rawcode);
        return ability == null ? 0 : SetAbilityLevel(unit, rawcode, ability.Level + delta);
    }
}
