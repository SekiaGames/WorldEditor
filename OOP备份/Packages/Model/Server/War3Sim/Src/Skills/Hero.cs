using System;
using System.Linq;
using ET.OpenWC3.War3Formats.Jass;

namespace ET.OpenWC3;

// 英雄能力 (对标 CAbilityHero): 力/敏/智 → 数值派生 + 等级/经验
// 属性贡献以 delta 应用到单位累加字段(保当前生命/法力百分比), 与 Buff 增量模型一致


public sealed class Hero : Ability
{
    public Hero() { _intrinsicMorphPersistence = true; }
    public override string Name => "英雄";
    public readonly HeroStat Str, Agi, Int;
    public PrimaryAttr Primary;
    public int HeroLevel = 1;
    public int Xp;
    public int SkillPoints = 1;   // 技能点 (初始1, 每升级+1)
    public int MaximumLevel=>Owner?.World?.GameplayConfigOrNull?.MaxHeroLevel
        ??War3GameplayConfig.Default.MaxHeroLevel;
    public bool XpSuspended;
    public bool AwaitingRevive;   // 死亡腐化完毕, 等待复活 (对标 isAwaitingRevive)
    public bool Reviving;         // 复活倒计时中 (对标 isReviving)
    bool _reviveStartNotified;
    public float ReviveLifeFactor => (Owner?.World?.GameplayConfig ?? War3GameplayConfig.Default).HeroReviveLifeFactor;
    public UnitLegacy Altar;            // 所属祭坛(复活点); 无则原地复活

    float _hp, _mp, _armor, _dmg, _atkSpd, _lifeRegen, _manaRegen;
    float _moveSpeed;
    public float PrimaryAttackDamageBonus=>_dmg;
    public float MovementSpeedBonus=>_moveSpeed;

    public Hero(PrimaryAttr primary, HeroStat str, HeroStat agi, HeroStat @int)
    { Primary = primary; Str = str; Agi = agi; Int = @int; }

    public override void OnAdd() => Recalculate();   // 属性派生(不依赖 World, Add 时即算)

    public override void OnRemove()
    {
        Owner.SpeedBonus=JassNativeReal.Add(Owner.SpeedBonus,-_moveSpeed);
        _moveSpeed=0;
    }

    // 工厂装配时还没有 World，OnAdd 只能使用默认系数。入世后必须立即
    // 切换到地图系数，否则第一次加属性会把已有属性的系数差额一起补算。
    public override void OnSpawn()
    {
        float mana = Owner.Mana;
        bool fullMana=mana>=Owner.MaxMana;
        Recalculate();
        // Fresh full-mana heroes remain full under map attribute coefficients;
        // explicitly authored partial mana remains an absolute value.
        Owner.Mana = fullMana?Owner.MaxMana:Math.Clamp(mana, 0, Owner.MaxMana);
    }

    // 进入等待复活状态 (死亡腐化完毕时由 UnitLegacy 调用)
    public void BeginAwaitRevive()
    {
        if (Owner.IsIllusion || AwaitingRevive || Reviving) return;
        AwaitingRevive = true;
        EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroRevivable,
            TriggerUnit=Owner,Target=Owner });
    }

    // 在祭坛开始复活 (对标 CAbilityReviveHero: 校验 awaitingRevive → reviving + 排队计时)
    public bool StartRevive(UnitLegacy altar,bool notifyStarted=true)
    {
        if (Owner.IsIllusion || !AwaitingRevive || Reviving) return false;
        AwaitingRevive = false; Reviving = true;
        Altar=altar;
        _reviveStartNotified=false;
        if(notifyStarted)NotifyReviveStarted();
        return true;
    }

    public void NotifyReviveStarted()
    {
        if(!Reviving||_reviveStartNotified)return;
        _reviveStartNotified=true;
        EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroReviveStart,
            TriggerUnit=Owner,Target=Owner });
    }

    public void CancelRevive()
    {
        if(!Reviving)return;
        Reviving=false;
        AwaitingRevive=!Owner.IsIllusion;
        Altar=null;
        bool notify=_reviveStartNotified;
        _reviveStartNotified=false;
        if(notify)EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroReviveCancel,
            TriggerUnit=Owner,Target=Owner });
    }

    public bool CompleteRevive(bool awaken=false)
    {
        if(Owner.IsIllusion||!Reviving)return false;
        Revive(awaken);
        return true;
    }

    // 复活完成 (对标 CUnit 复活完成时序: 清尸体/移到祭坛/部分回血/事件)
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
        // Native 678380 calls CUnit +0x180 before 677ef0 restores life.
        // Resolve while the hero is still dead/detached so buildings and living
        // units at the requested point are rejected before the revive event.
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

    // 重算属性→数值 (对标 calculateDerivatedFields): 以 delta 应用, 保生命/法力百分比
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

        ApplyMaxLifeDelta(hp - _hp); _hp = hp;
        ApplyMaxManaDelta(mp - _mp); _mp = mp;
        Owner.ArmorBonus += armor - _armor; _armor = armor;
        Owner.DamageBonus += dmg - _dmg; _dmg = dmg;
        Owner.AttackSpeedBonusPct += atkSpd - _atkSpd; _atkSpd = atkSpd;
        // 50b200 -> 50d0d0 -> 4007b0 installs strength regeneration as a
        // property modifier, independently of the authored regenType gate.
        Owner.AlwaysLifeRegenBonus += lifeRegen - _lifeRegen; _lifeRegen = lifeRegen;
        Owner.ManaRegen += manaRegen - _manaRegen; _manaRegen = manaRegen;
        Owner.SpeedBonus=JassNativeReal.Add(Owner.SpeedBonus,JassNativeReal.Add(moveSpeed,-_moveSpeed));
        _moveSpeed=moveSpeed;
    }

    void ApplyMaxLifeDelta(float delta)
    {
        if (delta == 0) return;
        float oldMax = Owner.MaxLife;
        Owner.MaxLifeBonus += delta;
        float newMax = Owner.MaxLife;
        if (oldMax > 0) Owner.Life = Owner.Life * newMax / oldMax;   // 保百分比 (对标 newLife=oldLife*newMax/oldMax)
    }
    void ApplyMaxManaDelta(float delta)
    {
        if (delta == 0) return;
        float oldMax = Owner.MaxMana;
        Owner.MaxManaBonus += delta;
        float newMax = Owner.MaxMana;
        if (oldMax > 0) Owner.Mana = Owner.Mana * newMax / oldMax;
    }

    // 获得经验 → 检查升级 → 重算 (对标 addXp)
    public void AddXp(int xp, bool suppressVisual = false)
    {
        if (Owner.IsIllusion || XpSuspended || xp <= 0 || HeroLevel >= MaximumLevel) return;
        ApplyExperience(unchecked(Xp + xp), suppressVisual);
    }

    // AddHeroXP: native integer -> real -> rounded integer (Game.dll 0x6F053B90),
    // **包括负增量**。原版 0x6F1D9DA0 入口没有任何 test/jle 符号门控:
    // 6f1d9ded 取参数 → 6f1d9dfe call 053b90 → 6f1d9e06 call 6f662f00。
    // 400 组原版数值样本证实负增量可减 XP (历史执行计划 2026-10-16 条:
    // 「负增量可生效; 原实现拒绝负数且直接整数相加, 已新增 AddScriptXp 修复」)。
    // 曾有实现拒绝负数, 已被证伪, 不得恢复。负增量只减 XP, 不降级。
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

    // 对标 Game.dll 0x6F50ADB0 段与 0x6F50C2B3..C2EF: 统计英雄技能槽的
    // 「剩余可学等级总数」Σ max(0, MaxLevel − Level)。
    // 原版固定 5 个槽 (hero+0xF4..+0x104, 每槽调 6F50A640 / 6F50C1F0);
    // 项目用「可学习技能集合」等价表达, 不做数量硬截断 —— 自定义地图可能经
    // AddAbility(..., learnable:true) 挂载额外英雄技能, 硬截断会让它们突然
    // 不可学, 是兼容性退化。容量语义只在此处定义, 升级裁剪与
    // UnitModifySkillPoints 共用, 避免再次分叉 (报告 7.2 / D03)。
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

    // 装配期护栏: 单位刚创建时可学习技能可能尚未挂全, 此时裁剪会把点数误清零。
    // 原版 5 槽在单位生成时即固定存在, 不会出现该中间态; 这是项目侧为兼容
    // 装配时序保留的兜底, 仅在「一个可学技能都没有」时跳过裁剪。
    bool HasLearnableSlots()
    {
        var abilities = Owner == null ? null : Owner.Abilities.Items;
        if(abilities==null)return false;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i]!=null&&abilities[i].Learnable)return true;
        return false;
    }

    // 唯一的经验/等级结算入口 (对标 0x6F662F00 -> 0x6F50A9D0)。
    // 三条 JASS native 归一化成「经验增量」后全部汇入此处, 但门控各不相同:
    //   AddHeroXP    : 0x6F1D9DA0 无符号门控, 增量可为负 (400 组原版样本证实);
    //                  负增量只减 XP、不降级 (结算循环只升不降)。
    //   SetHeroXP    : 0x6F1F5947 sub / 0x6F1F594B jle 拒绝非正增量。
    //   SetHeroLevel : 0x6F1F5859 sub / 0x6F1F585D jle 拒绝非正增量。
    // 后两者的门控在各自 native 层完成, 本入口**不代做**, 否则会误伤 AddHeroXP
    // 的负增量 (第二轮报告曾把该门控错误泛化到三入口, 已按字节证据勘误)。
    // 击杀经验等内部来源仍直接走 ApplyExperience, 共享同一份结算核心 (D01)。
    public void ApplyHeroExperienceDelta(int delta,bool suppressVisual=false)
    {
        if(Owner.IsIllusion||XpSuspended)return;
        // 饱和加法: 极大增量不得回绕成相反符号 (会写坏存档 / 让升级循环失效)。
        long total=(long)Xp+delta;
        ApplyExperience(total>int.MaxValue?int.MaxValue:total<int.MinValue?int.MinValue:(int)total,suppressVisual);
    }

    // 对标 0x6F50C280..C2FA (UnitModifySkillPoints 实体)。判定顺序不可交换:
    //   delta = max(delta, −points) → delta==0 早退(完全不写内存)
    //   → delta = min(delta, RemainingSkillCapacity()) → points += delta
    // 上界是「容量本身」而非「容量 − 当前点数」, 故允许 points > capacity 的
    // 中间态; 压回由升级结算的裁剪负责, 此处不得额外裁剪 (报告 7.5)。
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
            // O3: 原版附带门控 levelIndex < MaxHeroLevel; 这里的循环条件在
            // 自增之前求值, 与之等价, 正常路径恒真 (D04, 不额外加分支)。
            HeroLevel++;
            SkillPoints++;   // 每升级 +1 技能点 (对标 skillPoints++)
        }
        // 50acc5 -> 50ace1 caps the stored XP after reaching maximum level.
        if (HeroLevel >= MaximumLevel)
            Xp = (Owner.World?.GameplayConfig ?? War3GameplayConfig.Default).XpToReach(MaximumLevel);
        if (HeroLevel > before)
        {
            // O7: 0x6F50ADAA mov [edi+0x90], ecx —— 仅当本次发生过升级,
            // 才把技能点裁到 Σ(剩余可学等级); 未升级绝不触碰点数 (Oracle A4/A5/A7)。
            // 顺序与 50a9d0 一致: 逐级发点 → 钉 XP → 裁剪 → 一次事件。
            if(HasLearnableSlots())
                SkillPoints=Math.Min(SkillPoints,RemainingSkillCapacity());
            // 50a9d0 finishes level/point changes and XP capping before one notification.
            Recalculate();
            EventBus.Fire(Owner.World, new EventContext { Event=GameEvent.HeroLevel,
                Source=Owner,Target=Owner,TriggerUnit=Owner,TriggerPlayerId=Owner.PlayerId,
                SuppressLevelUpVisual=suppressVisual });
        }
    }

    // 学习/升级一个技能 (对标 learnSkill + innerCheckCanUse): 扣点, 未学则起1级/已学则+1级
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
        ab.SetLevel(ab.Level + 1, ab.MaxLevel);   // 逐级走 OnLevelUp (对标 vtable +0x2e4)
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
