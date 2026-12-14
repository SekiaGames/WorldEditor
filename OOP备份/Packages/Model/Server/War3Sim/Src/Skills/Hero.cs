using System;
using System.Linq;
using ET.OpenWC3.War3Formats.Jass;

namespace ET.OpenWC3;



public sealed class Hero : Ability
{
    internal void ApplyOnRemove()
    {
        Owner.SpeedBonus=JassNativeReal.Add(Owner.SpeedBonus,-CachedMoveSpeed);
                CachedMoveSpeed=0;
    }

    internal void ApplyOnAdd()
    {
        UnitHeroAbilityState state = ET.OpenWC3.Game.HeroAbilityStateSystem.Ensure(this);
                if (state != null && !state.Progression.Initialized)
                {
                    ref HeroProgression progression = ref state.Progression;
                    progression.Str = _detached.Str;
                    progression.Agi = _detached.Agi;
                    progression.Int = _detached.Int;
                    progression.Primary = _detached.Primary;
                    progression.HeroLevel = _detached.HeroLevel;
                    progression.Xp = _detached.Xp;
                    progression.SkillPoints = _detached.SkillPoints;
                    progression.XpSuspended = _detached.XpSuspended;
                    progression.AwaitingRevive = _detached.AwaitingRevive;
                    progression.Reviving = _detached.Reviving;
                    progression.Altar = _detached.Altar;
                    progression.Initialized = true;
                }
                Recalculate();   // 属性派生(不依赖 World, Add 时即算);
    }

    internal void ApplyOnSpawn()
    {
        float mana = Owner.Mana;
                bool fullMana=mana>=Owner.MaxMana;
                Recalculate();
                // Fresh full-mana heroes remain full under map attribute coefficients;
                // explicitly authored partial mana remains an absolute value.
                Owner.Mana = fullMana?Owner.MaxMana:Math.Clamp(mana, 0, Owner.MaxMana);
    }

    public Hero() { _intrinsicMorphPersistence = true; }
    public override string Name => "英雄";
    private HeroProgression _detached;
    private ref HeroProgression Live
    {
        get
        {
            UnitHeroAbilityState state = ET.OpenWC3.Game.HeroAbilityStateSystem.Ensure(this);
            return ref (state != null ? ref state.Progression : ref _detached);
        }
    }
    public ref HeroStat Str => ref Live.Str;
    public ref HeroStat Agi => ref Live.Agi;
    public ref HeroStat Int => ref Live.Int;
    public PrimaryAttr Primary { get => Live.Primary; set => Live.Primary = value; }
    public int HeroLevel { get => Live.HeroLevel; set => Live.HeroLevel = value; }
    public int Xp { get => Live.Xp; set => Live.Xp = value; }
    public int SkillPoints { get => Live.SkillPoints; set => Live.SkillPoints = value; }   // 技能点 (初始1, 每升级+1)
    public int MaximumLevel=>Owner?.World?.GameplayConfigOrNull?.MaxHeroLevel
        ??War3GameplayConfig.Default.MaxHeroLevel;
    public bool XpSuspended { get => Live.XpSuspended; set => Live.XpSuspended = value; }
    public bool AwaitingRevive { get => Live.AwaitingRevive; set => Live.AwaitingRevive = value; }
    public bool Reviving { get => Live.Reviving; set => Live.Reviving = value; }
    bool ReviveStartNotified
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.ReviveStartNotified(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetReviveStartNotified(this, value);
    }
    float CachedHp
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedHp(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedHp(this, value);
    }
    float CachedMp
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedMp(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedMp(this, value);
    }
    float CachedArmor
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedArmor(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedArmor(this, value);
    }
    float CachedDamage
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedDamage(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedDamage(this, value);
    }
    float CachedAttackSpeed
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedAttackSpeed(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedAttackSpeed(this, value);
    }
    float CachedLifeRegen
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedLifeRegen(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedLifeRegen(this, value);
    }
    float CachedManaRegen
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedManaRegen(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedManaRegen(this, value);
    }
    float CachedMoveSpeed
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedMoveSpeed(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedMoveSpeed(this, value);
    }
    public float ReviveLifeFactor => (Owner?.World?.GameplayConfig ?? War3GameplayConfig.Default).HeroReviveLifeFactor;
    public UnitLegacy Altar { get => Live.Altar; set => Live.Altar = value; }            // 所属祭坛(复活点); 无则原地复活

    public float PrimaryAttackDamageBonus=>CachedDamage;
    public float MovementSpeedBonus=>CachedMoveSpeed;

    public Hero(PrimaryAttr primary, HeroStat str, HeroStat agi, HeroStat @int)
    { Primary = primary; Str = str; Agi = agi; Int = @int; }



    // 工厂装配时还没有 World，OnAdd 只能使用默认系数。入世后必须立即
    // 切换到地图系数，否则第一次加属性会把已有属性的系数差额一起补算。


    // 进入等待复活状态 (死亡腐化完毕时由 UnitLegacy 调用)
    public void BeginAwaitRevive()
    {
        if (Owner.IsIllusion || AwaitingRevive || Reviving) return;
        AwaitingRevive = true;
        EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroRevivable,
            TriggerUnit=Owner,Target=Owner });
    }

    public bool StartRevive(UnitLegacy altar,bool notifyStarted=true)
    {
        if (Owner.IsIllusion || !AwaitingRevive || Reviving) return false;
        AwaitingRevive = false; Reviving = true;
        Altar=altar;
        ReviveStartNotified=false;
        if(notifyStarted)NotifyReviveStarted();
        return true;
    }

    public void NotifyReviveStarted()
    {
        if(!Reviving||ReviveStartNotified)return;
        ReviveStartNotified=true;
        EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroReviveStart,
            TriggerUnit=Owner,Target=Owner });
    }

    public void CancelRevive()
    {
        if(!Reviving)return;
        Reviving=false;
        AwaitingRevive=!Owner.IsIllusion;
        Altar=null;
        bool notify=ReviveStartNotified;
        ReviveStartNotified=false;
        if(notify)EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroReviveCancel,
            TriggerUnit=Owner,Target=Owner });
    }

    public bool CompleteRevive(bool awaken=false)
    {
        if(Owner.IsIllusion||!Reviving)return false;
        Revive(awaken);
        return true;
    }

    void Revive(bool awaken=false)
    {
        Reviving = false;
        var u = Owner;
        if (Altar != null)
        {
            // EP782/783: native 3e4a20 calls producer placement 650cb0,
            // then slot180 with correction=!found, before 677ef0 restores
            // life. 3e4ae3..3e4aef does not filter the hero's movement type:
            // Hover (e.g. Ulic) and custom flying/sea heroes need this search
            // too, otherwise they are revived at the altar centre.
            Vec2 before = u.Pos;
            bool producerFound = false, correctionFound = false;
            Vec2 placement = !u.IsBuilding
                && u.PathingTexture == null && u.World.PathingMap != null
                ? u.World.PathingMap.ResolveAltarRevive(u, Altar,
                    out producerFound, out correctionFound) : Altar.Pos;
            u.Transform.Pos = placement;
            u.Transform.MarkWriter("altar-revive");
            u.TeleportVersion++;
        }
        u.Flags &= ~UnitFlags.Dead;
        u.ResetDeathState();
        var config=u.World.GameplayConfig;
        u.Life = awaken?Math.Max(1,u.MaxLife*config.HeroAwakenLifeFactor):u.MaxLife*ReviveLifeFactor;
        RestoreReviveMana(awaken);
        u.CancelOrders();
        EventBus.Fire(u.World, new EventContext { Event = GameEvent.UnitRevived, Source = u, Target = u });
    }

    public bool ForceRevive(Vec2 position,bool showEffects)
    {
        // 6783b3..6783b8 requires native dead bit100 before relocation or
        // revival callbacks. In particular, a revive listener cannot revive
        // the now-living hero again and synchronously redispatch itself.
        if(Owner?.World==null||Owner.IsIllusion||Owner.Alive)return false;
        AwaitingRevive=false;
        Reviving=false;
        Owner.Pos=position;
        Owner.World.ResolveUnitPositionBeforeRevive(Owner);
        Owner.Flags&=~UnitFlags.Dead;
        Owner.ResetDeathState();
        // ReviveHero/ReviveHeroLoc relocate the unit. The presentation layer
        // interpolates RenderPosition toward UnitLegacy.Pos for normal 20 Hz motion;
        // without the teleport notification a revived hero glides from its
        // corpse to the revive point at move speed. Native revival places the
        // unit immediately, so snap the render sample like SetUnitPosition.
        Owner.TeleportVersion++;
        Owner.Life=Math.Max(1,Owner.MaxLife*ReviveLifeFactor);
        RestoreReviveMana();
        Owner.CancelOrders();
        EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.UnitRevived,
            Source=Owner,Target=Owner });
        return true;
    }

    void RestoreReviveMana(bool awaken=false)
    {
        var config = Owner.World?.GameplayConfig ?? War3GameplayConfig.Default;
        // Native 6f3e4a20 selects starting mana OR a fraction of max mana.
        float start=awaken?config.HeroAwakenManaStart:config.HeroReviveManaStart;
        float factor=awaken?config.HeroAwakenManaFactor:config.HeroReviveManaFactor;
        Owner.Mana = Math.Clamp(start != 0
            ? Owner.Health.InitialMana : Owner.MaxMana * factor, 0, Owner.MaxMana);
    }

    int PrimaryValue() => Primary switch
    {
        PrimaryAttr.Agility => Agi.Current,
        PrimaryAttr.Intelligence => Int.Current,
        _ => Str.Current,
    };

    internal void ApplyAttributeBonus(int strength, int agility, int intelligence)
    {
        Str.Bonus += strength;
        Agi.Bonus += agility;
        Int.Bonus += intelligence;
        Recalculate();
    }

    public void Recalculate()
    {
        Str.Calculate(HeroLevel); Agi.Calculate(HeroLevel); Int.Calculate(HeroLevel);
        int str = Str.Current, agi = Agi.Current, intel = Int.Current;
        var cfg = Owner.World?.GameplayConfig ?? War3GameplayConfig.Default;

        float hp = str * cfg.HeroStrHitPointBonus;
        float mp = intel * cfg.HeroIntManaBonus;
        float armor = cfg.HeroAgiDefenseBase + agi * cfg.HeroAgiDefenseBonus;
        float atkSpd = agi * cfg.HeroAgiAttackSpeedBonus;
        float dmg = PrimaryValue() * cfg.HeroStrAttackBonus;
        float lifeRegen = str * cfg.HeroStrRegenBonus;
        float manaRegen = intel * cfg.HeroIntRegenBonus;
        // 50b3c0/50d390: agility contributes a flat movement bonus; refresh
        // sends only the difference from the previously cached contribution.
        float moveSpeed=JassNativeReal.Multiply(JassNativeReal.FromInteger(agi),cfg.AgiMoveBonus);

        ApplyMaxLifeDelta(hp - CachedHp); CachedHp = hp;
        ApplyMaxManaDelta(mp - CachedMp); CachedMp = mp;
        Owner.ArmorBonus += armor - CachedArmor; CachedArmor = armor;
        Owner.DamageBonus += dmg - CachedDamage; CachedDamage = dmg;
        Owner.AttackSpeedBonusPct += atkSpd - CachedAttackSpeed; CachedAttackSpeed = atkSpd;
        // 50b200 -> 50d0d0 -> 4007b0 installs strength regeneration as a
        // property modifier, independently of the authored regenType gate.
        Owner.AlwaysLifeRegenBonus += lifeRegen - CachedLifeRegen; CachedLifeRegen = lifeRegen;
        Owner.ManaRegen += manaRegen - CachedManaRegen; CachedManaRegen = manaRegen;
        Owner.SpeedBonus=JassNativeReal.Add(Owner.SpeedBonus,JassNativeReal.Add(moveSpeed,-CachedMoveSpeed));
        CachedMoveSpeed=moveSpeed;
    }

    void ApplyMaxLifeDelta(float delta)
    {
        if (delta == 0) return;
        float oldMax = Owner.MaxLife;
        Owner.MaxLifeBonus += delta;
        float newMax = Owner.MaxLife;
        if (oldMax > 0) Owner.Life = Owner.Life * newMax / oldMax;
    }
    void ApplyMaxManaDelta(float delta)
    {
        if (delta == 0) return;
        float oldMax = Owner.MaxMana;
        Owner.MaxManaBonus += delta;
        float newMax = Owner.MaxMana;
        if (oldMax > 0) Owner.Mana = Owner.Mana * newMax / oldMax;
    }

    public void AddXp(int xp, bool suppressVisual = false)
    {
        if (Owner.IsIllusion || XpSuspended || xp <= 0 || HeroLevel >= MaximumLevel) return;
        ApplyExperience(unchecked(Xp + xp), suppressVisual);
    }

    public void AddScriptXp(int xp,bool suppressVisual=false)
    {
        if (Owner.IsIllusion || XpSuspended || xp==0) return;
        float value=JassNativeReal.FromInteger(xp);
        int delta=JassNativeReal.ToIntegerUnchecked(MathF.Floor(JassNativeReal.Add(value,0.5f)));
        ApplyHeroExperienceDelta(delta,suppressVisual);
    }

    public void AddKillExperience(float share, bool neutralOwner)
    {
        if (Owner.IsIllusion || XpSuspended || share == 0 || HeroLevel >= MaximumLevel) return;
        var config=Owner.World?.GameplayConfig??War3GameplayConfig.Default;
        ApplyExperience(config.KillExperienceTotal(Xp,HeroLevel,share,neutralOwner),false);
    }

    public int RemainingSkillCapacity()
    {
        var abilities = Owner == null ? null : Owner.Abilities.Items;
        if(abilities==null)return 0;
        int sum=0;
        for(int i=0;i<abilities.Count;i++)
        {
            Ability ab=abilities[i];
            if(ab==null||!ab.Learnable)continue;
            int remaining=ab.MaxLevel-ab.Level;
            if(remaining>0)sum+=remaining;
        }
        return sum;
    }

    bool HasLearnableSlots()
    {
        var abilities = Owner == null ? null : Owner.Abilities.Items;
        if(abilities==null)return false;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i]!=null&&abilities[i].Learnable)return true;
        return false;
    }

    public void ApplyHeroExperienceDelta(int delta,bool suppressVisual=false)
    {
        if(Owner.IsIllusion||XpSuspended)return;
        // 饱和加法: 极大增量不得回绕成相反符号 (会写坏存档 / 让升级循环失效)。
        long total=(long)Xp+delta;
        ApplyExperience(total>int.MaxValue?int.MaxValue:total<int.MinValue?int.MinValue:(int)total,suppressVisual);
    }

    public bool ModifySkillPoints(int delta)
    {
        int points=SkillPoints;
        if (delta < -points) delta = -points;
        if(delta==0)return true;
        int capacity=RemainingSkillCapacity();
        if(delta>capacity)delta=capacity;
        long result=(long)points+delta;
        SkillPoints=result>int.MaxValue?int.MaxValue:(int)result;
        return true;
    }

    void ApplyExperience(int totalXp, bool suppressVisual)
    {
        Xp = totalXp;
        int before = HeroLevel;
        while (HeroLevel < MaximumLevel && Xp >= (Owner.World?.GameplayConfig ?? War3GameplayConfig.Default).XpToReach(HeroLevel + 1))
        {
            HeroLevel++;
            SkillPoints++;
        }
        // 50acc5 -> 50ace1 caps the stored XP after reaching maximum level.
        if (HeroLevel >= MaximumLevel)
            Xp = (Owner.World?.GameplayConfig ?? War3GameplayConfig.Default).XpToReach(MaximumLevel);
        if (HeroLevel > before)
        {
            if(HasLearnableSlots())
                SkillPoints=Math.Min(SkillPoints,RemainingSkillCapacity());
            // 50a9d0 finishes level/point changes and XP capping before one notification.
            Recalculate();
            EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroLevel,
                Source=Owner,Target=Owner,TriggerUnit=Owner,TriggerPlayerId=Owner.PlayerId,
                SuppressLevelUpVisual=suppressVisual });
        }
    }

    public bool LearnSkill(Ability ab)
    {
        if (!CanLearnSkill(ab)) return false;
        // 前置依赖 (学本技能需 Prereq 已达 PrereqLevel 级)
        if (ab.Prereq != null)
        {
            var pre = FindPrerequisite(ab.Prereq);
            if (pre == null || pre.Level < ab.PrereqLevel)
            { {} return false; }
        }
        SkillPoints--;
        ab.SetLevel(ab.Level + 1, ab.MaxLevel);
        EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroSkill,
            Source=Owner,Target=Owner,TriggerUnit=Owner,TriggerPlayerId=Owner.PlayerId,
            LearnedSkillId=FourCC(ab.Rawcode),LearnedSkillLevel=ab.Level });
        return true;
    }

    public bool CanLearnSkill(Ability ab)
    {
        if (Owner?.IsIllusion==true||IsRuntimeLocked||ab == null || !ab.Learnable || SkillPoints <= 0
            || ab.Level >= ab.MaxLevel
            || HeroLevel < ab.RequiredHeroLevel(ab.Level + 1))
            return false;
        if (ab.Prereq == null) return true;
        Ability prerequisite = FindPrerequisite(ab.Prereq);
        return prerequisite != null && prerequisite.Level >= ab.PrereqLevel;
    }

    Ability FindPrerequisite(Type type)
    {
        var abilities=Owner?.Abilities.Items;
        if(abilities==null)return null;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i].GetType()==type)return abilities[i];
        return null;
    }

    static int FourCC(string value)
    {
        int result=0;
        foreach(char c in (value??"").Take(4))result=(result<<8)|(byte)c;
        return result;
    }

    // 自动加点: 优先满足前置(某技能前置未达 → 先升前置), 否则广度优先升最低级技能
    bool TryAutoLearn()
    {
        // 1) 找前置未满足的可学技能, 先升其前置
        foreach (var a in Owner.Abilities)
        {
            if (!a.Learnable || a.Level >= a.MaxLevel || a.Prereq == null) continue;
            var pre = FindPrerequisite(a.Prereq);
            if (pre != null && pre.Level < a.PrereqLevel && CanLearn(pre))
                return LearnSkill(pre);
        }
        // 2) 广度优先: 升当前等级最低的可学技能
        Ability pick = null;
        foreach (var a in Owner.Abilities)
        {
            if (!CanLearn(a)) continue;
            if (pick == null || a.Level < pick.Level) pick = a;
        }
        return pick != null && LearnSkill(pick);

        bool CanLearn(Ability a) => CanLearnSkill(a);
    }
}
