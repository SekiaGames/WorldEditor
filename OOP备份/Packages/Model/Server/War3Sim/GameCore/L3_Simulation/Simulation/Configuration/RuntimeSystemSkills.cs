﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// 第 3 步 · 批次 3：采集/经济/指令/侦测/嘲讽等系统类技能。
///
/// 这些是**引擎基础设施型**技能（不是英雄战斗技能）—— 第3步任务书 2.1~2.10
/// 明确要求它们"在游戏主循环层面实现，而非走英雄技能管线"。
/// 参数全部取自 AbilityData.slk 实测。
///
/// 本批覆盖:
///   Ahar/Ahrl 采木      DataA=每刀量 DataB=木材容量 Dur=1.1~1.35 Area=900
///   Aaha 侍僧采金       Dur=1
///   Arel/Arll 生命恢复   DataA=1~2
///   Artn(Argl/Argd/Arlm) 资源返回 DataA=运金 DataB=运木
///   Adtg/Adt1/Adts/Atru 侦测 DataA=3
///   Atau/Anta 嘲讽       DataA=10 Area=450
///   Arpb 雕像恢复        DataA=25(生命) DataB=25(魔法) Area=700 Dur=1
///   Aabr 雕像恢复光环    DataA=0.004 DataB=1 Area=700
///   Aapl 瘟疫光环        DataA=120 DataB=1 DataC=10 Area=176~250 UnitID=uplg
///   Aave 复仇者形态      DataA=uobs(美术) DataB=31 UnitID=ubsp Dur=1.1
///   Aast 祖先灵魂        DataA=1 DataB=0.25
///   Adtn 小精灵自爆      DataA=50 DataB=225 Area=300
///   Adec 分离            DataA=earc DataB=ehip
///   Aroc 火箭攻击        DataA=25 DataB=630 DataC=9 Area=500 Dur=1
///   Arst 维修(不死)      DataA=0.35 DataB=1.5
///   Aoe2(Adch) 驱散(旧)  DataB=300 Area=200
/// </summary>

#region 采集：伐木/采金（Ahar / Ahrl / Aaha）
/// <summary>
/// 采集物编与真实货物状态。Ahar/Ahrl 的 DataA 为每刀量，DataB 为木材容量；
/// Ahar 另以 DataC 配置采金量。采集、往返、消耗资源点与交付均由
/// PlayerHarvestOrder 执行，本能力不在闲置时自行生成货物。
/// </summary>


public sealed class RuntimeHarvestAbility(War3ObjectData objects) : Ability
{
    internal UnitLegacy RememberedMine { get; set; }
    internal int RememberedTreeCreationNumber { get; set; }=-1;
    internal Vec2 RememberedTreePosition { get; set; }
    // The native post-hit recovery timer belongs to the ability, so replacing
    // the harvest order cannot skip it (419560/418cc0).
    internal double LumberRecoveryUntil { get; set; }
    // 3d9100 / 3ffa20: eight timed rejection records belong to the ability,
    // so replacing an order cannot immediately retry the same blocked tree.
    // 00ad50 initializes be727c to 10 seconds.
    readonly (int CreationNumber,double Until)[] _rejectedTrees=new (int,double)[8];
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    /// <summary>木材携带上限(DataB)。</summary>
    /// <summary>Ahar 每次采金量(DataC)。</summary>
    public int GoldPerTrip=>Math.Max(0,GetLevelInt("DataC"));
    /// <summary>每次伐木量(DataA)。</summary>
    public int LumberPerTrip=>Math.Max(0,GetLevelInt("DataA"));
    /// <summary>采集周期秒(Dur)。</summary>
    public float Interval { get; private set; }
    /// <summary>资源点搜索半径(Area)。</summary>
    public float Radius { get; private set; }
    /// <summary>是否仅采金；通用 Ahar 支持采金和伐木。</summary>
    public bool HarvestsGold { get; private set; }

    public void RefreshHarvestData()
    {
        int level=Math.Max(1,Level);
        // Native 3fdf00: DataA -> chop amount, DataB -> lumber capacity;
        // 3fde40 adds Ahar's DataC -> gold load.
        Interval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,1f));
        // 物编实测(Static/MpqOut/War3Patch/Units/AbilityData.slk):
        //   Ahar/Ahrl/Ahr2 的 Area1 = 900(非零)  -> 读得到, fallback 不生效;
        //   Aaha(侍僧采金)的 Area 为空-> fallback 生效。
        // 因此这里保留 900 并**显式留痕**: 走通用告警通道只会说"缺字段",
        // 排查者无法判断"这个 900 是有据的缺省还是遗漏"。这里额外说明来源。
        int radiusLevel=Math.Max(1,Level);
        float harvestedRadius=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",radiusLevel,900);
        // 保留 900(见上)。这里额外打一条**独立 key** 的说明日志: 通用告警用的
        // key 是 "rawcode|Area|level", 已经被ReadString 内部占用并去重,
        // 若沿用同一个 key 这条说明会被静默吞掉。改用带语义后缀的 key 区分。
        if(harvestedRadius==900f)
            {}
        Radius=Math.Max(0,harvestedRadius);
        string code=(ObjectData?.GetString("code",ObjectData?.BaseId)??"").ToUpperInvariant();
        // Aaha=侍僧采金; Ahar=通用采集(兽族/人族)
        HarvestsGold=code.Equals("AAHA",StringComparison.Ordinal)||LumberPerTrip<=0&&GoldPerTrip>0;
    }
    public override void OnAdd()=>RefreshHarvestData();
    public override void OnLevelUp()=>RefreshHarvestData();
    public override void OnLevelDown()=>RefreshHarvestData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    /// <summary>当前携带金币数(满载后由订单层交付)。</summary>
    public int CarriedGold=>Owner?.HarvestCargoGold==true?Owner.HarvestCargo:0;
    /// <summary>当前携带木材数(满载后由订单层交付)。</summary>
    public int CarriedLumber=>Owner?.HarvestCargoGold==false?Owner.HarvestCargo:0;

    /// <summary>满载时清空携带量并返回本次可交付的数量(供订单层调用)。</summary>
}
#endregion

#region 资源返回（Argl / Argd / Arlm，共享 code=Artn）
/// <summary>
/// 资源返回：工人把携带的金/木交回主基地。
/// 物编实测 Artn 族: Argl DataA=1(运金) DataB=1(运木)；Argd 只运金；Arlm 只运木。
/// </summary>


public sealed class RuntimeReturnResourceAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int GoldAmount { get; private set; }
    public int LumberAmount { get; private set; }

    public void RefreshReturnResourceData()
    {
        int level=Math.Max(1,Level);
        GoldAmount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        LumberAmount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,0));
    }
    public override void OnLevelUp()=>RefreshReturnResourceData();
    public override void OnLevelDown()=>RefreshReturnResourceData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        // 返回动作由订单层(走到基地)驱动, 到达时由 World 调用 Deliver 结算。
        Deliver();
    }
    /// <summary>
    /// 交付资源(可由订单层在到达基地时直接调用)。
    ///
    /// ★ 与 <see cref="RuntimeHarvestAbility"/> 同理: 玩家状态字典是
    ///   `JassGameNatives` 私有, 模拟层拿不到容器。这里只对外**声明**应交付的
    ///   数量, 真正的入账与 `PlayerStateChanged` 广播由 JASS 层
    ///   `AddItemResource(playerId, state, amount)` 完成(见
    ///   `JassGameNatives.OrdersAndItems`)—— 那里有唯一且正确的实现。
    /// </summary>
    public void Deliver()
    {
        PendingGold=GoldAmount;
        PendingLumber=LumberAmount;
    }

    /// <summary>本次待交付的金币(由 JASS 层消费后清零)。</summary>
    public int PendingGold { get; private set; }
    /// <summary>本次待交付的木材(由 JASS 层消费后清零)。</summary>
    public int PendingLumber { get; private set; }

    /// <summary>JASS 层取走待交付数量并清零。</summary>
}
#endregion

#region 侦测（Adet / Atru / Adts）
/// <summary>CAbilityDetector: Rng radius, DataA detection type, owned by the unit's player.</summary>


public sealed class RuntimeDetectAbility : Ability
{
    public RuntimeDetectAbility() { _isPassiveOverride = true; }
    public RuntimeDetectAbility(War3ObjectData objects) { HasPersistentCasterArts = true; }

    // Stock Adts uses CasterArt/Casterattach for the tower's persistent sentry eye.
    readonly HashSet<UnitLegacy> _revealed=[];
    int _player=-1;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int DetectionLevel { get; private set; }
    public float Radius { get; private set; }
    public void RefreshDetectData()
    {
        int level=Math.Max(1,Level);
        DetectionLevel=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0);
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Rng",level,0));
        RefreshDetection();
    }
    public override void OnAdd()=>RefreshDetectData();
    public override void OnSpawn()=>RefreshDetectData();
    public override void OnLevelUp()=>RefreshDetectData();
    public override void OnLevelDown()=>RefreshDetectData();
    public override void OnTick(float dt)=>RefreshDetection();
    public override void OnDisabledStateChanged()=>RefreshDetection();
    public override void OnDeath()=>ClearDetection();
    public override void OnRemove()=>ClearDetection();
    void ClearDetection()
    {
        foreach(var unit in _revealed)unit.RemoveAbilityDetection(_player);
        _revealed.Clear();_player=-1;
    }
    bool Eligible(UnitLegacy unit)=>unit.Alive&&!unit.Removed&&!unit.Hidden
        &&unit.Invisible&&Owner.World.AreEnemies(Owner,unit)
        &&Vec2.Dist(Owner.Pos,unit.Pos)<=Radius;
    void RefreshDetection()
    {
        if(Owner?.World==null||!Owner.Alive||Owner.Removed||Owner.Hidden
            ||IsDisabled||Level<=0||DetectionLevel<=0||Radius<=0)
        {ClearDetection();return;}
        if(_player!=Owner.PlayerId){ClearDetection();_player=Owner.PlayerId;}
        foreach(var unit in _revealed.ToArray())
            if(!Eligible(unit)){unit.RemoveAbilityDetection(_player);_revealed.Remove(unit);}
        foreach(var unit in RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,Radius))
            if(Eligible(unit)&&_revealed.Add(unit))unit.AddAbilityDetection(_player);
    }
}
#endregion

#region 嘲讽（Atau / Anta）
/// <summary>
/// 嘲讽：命令范围内最多 DataA 个合法敌人攻击施法者；DataA=0 不限数量。
/// 物编实测 Atau DataA=10 Area=450；Anta(野怪嘲讽) DataA=10 Area=450。

/// </summary>

public sealed class RuntimeTauntAbility : Ability
{
    public RuntimeTauntAbility() { _isPassiveOverride = false; }
    TargetFlags _allowedTargets;
    // Native +30c (6f5637e0) returns active instant-command flags 0x300001.
    // Custom maps may use a PassiveButtons texture for this castable ability.
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int MaximumTargets { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshTauntData()
    {
        int level=Math.Max(1,Level);
        MaximumTargets=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        OrderId="taunt";
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshTauntData();
    public override void OnLevelDown()=>RefreshTauntData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public bool IsEligibleTarget(UnitLegacy unit)=>unit!=null&&unit.Alive&&!unit.Removed&&!unit.Hidden
        &&!Owner.World.AreAllied(Owner,unit)&&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
        &&unit.Attack!=null&&unit.SelectWeapon(Owner).Present
        &&Vec2.Dist(Owner.Pos,unit.Pos)<=Math.Max(0,ConfiguredAreaOfEffect);
    public bool TryAcquireComputerPoint(out Vec2 point)
    {point=Owner.Pos;return CheckCanUse(null,point)&&RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,Math.Max(0,ConfiguredAreaOfEffect)).Any(IsEligibleTarget);}

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null||Owner.Removed||!Owner.Alive||IsDisabled||Level<1)return;
        IEnumerable<UnitLegacy> candidates=RuntimeSpatialUnitQuery.Around(world,Owner.Pos,Math.Max(0,ConfiguredAreaOfEffect)).Where(IsEligibleTarget);
        // 587050 sorts squared distance first; stock Dur/HeroDur and DataB/C
        // are zero. Custom alliance/status priorities need their own contract.
        if(GetLevelFloat("DataB")==0&&GetLevelFloat("DataC")==0)
            candidates=candidates.OrderBy(unit=>(Owner.Pos-unit.Pos).LengthSquared)
                .ThenByDescending(unit=>unit.SimulationId);
        else candidates=candidates.OrderBy(unit=>unit.SimulationId);
        foreach(UnitLegacy victim in (MaximumTargets==0?candidates:candidates.Take(MaximumTargets)).ToArray())
        {
            victim.CancelOrders();
            victim.ForceIssue(new COrderTarget(Owner));
        }
    }

}
#endregion

#region 瘟疫光环（Aapl：AAP1~AAP4）
/// <summary>
/// Disease Cloud: DataA is disease duration, DataB damage/second, and

/// DataC cloud-unit duration. Infection remains after leaving the aura.
/// </summary>

public sealed class RuntimePlagueAuraAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float DamagePerSecond { get; private set; }
    public float InfectionDuration { get; private set; }
    public float CloudDuration { get; private set; }
    public float Radius { get; private set; }
    public string PlagueUnitRawcode { get; private set; }="";
    TargetFlags _targets;
    float _timer;

    public void RefreshPlagueAuraData()
    {
        int level=Math.Max(1,Level);
        InfectionDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        CloudDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,ConfiguredAreaOfEffect));
        string unit=RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",level);
        PlagueUnitRawcode=string.IsNullOrWhiteSpace(unit)||unit=="-"
            ?"":unit.Length>4?unit[..4]:unit;
        _targets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_targets==TargetFlags.None)
            _targets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshPlagueAuraData();
    public override void OnLevelDown()=>RefreshPlagueAuraData();

    public override void OnDeath()
    {
        base.OnDeath();
        if(Owner?.World==null||Owner.Removed||Owner.IsIllusion||Level<1
            ||IsDisabled||IsTechTreeLocked||CloudDuration==-1)return;
        // CAbilityAuraPlague death-phase callback reads DataC and UnitID;
        // uplg's own DataC=-1 prevents recursive death clouds.
        RuntimePlagueCloud.Spawn(objects,Owner.World,PlagueUnitRawcode,Owner.Pos,
            CloudDuration,Owner.Team,Owner.PlayerId,Owner.Facing);
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        World world=Owner?.World;
        if(world==null||!Owner.Alive||Owner.Removed||Level<1||IsDisabled
            ||IsTechTreeLocked||DamagePerSecond<=0||InfectionDuration<=0)return;
        _timer-=Math.Max(0,dt);
        if(_timer>0)return;
        _timer=1f;   // 原版瘟疫光环每秒一跳
        using var query=RuntimeSpatialUnitQuery.RentAround(world,Owner.Pos,Radius);
        var targets=query.Units;int count=0;
        for(int i=0;i<targets.Count;i++)
        {
            UnitLegacy unit=targets[i];
            if(unit.Alive&&!unit.Removed&&!unit.Is(Classification.Undead)
                &&unit.CanBeTargetedBy(Owner,_targets,useHeroSpellRules:true)
                &&Vec2.Dist(Owner.Pos,unit.Pos)<=Radius)targets[count++]=unit;
        }
        targets.RemoveRange(count,targets.Count-count);world.SortUnitsBySimulationId(targets);
        foreach(UnitLegacy victim in targets)
        {
            RuntimePlagueBuff existing=victim.Abilities.OfType<RuntimePlagueBuff>().FirstOrDefault();
            if(existing!=null)
            {existing.Refresh(InfectionDuration,DamagePerSecond,Owner,this);continue;}
            var buff=new RuntimePlagueBuff(DamagePerSecond)
            {
                Caster=Owner,SourceAbility=this,
            };
            string id=BuffRawcodes.FirstOrDefault()??"Bapl";
            var data=objects?.GetBuff(id);
            if(data!=null)buff.BindBuffObjectData(id,data,Math.Max(1,Level),Owner,this);
            buff.ApplyDuration(InfectionDuration,InfectionDuration);
            victim.AddAbility(buff);
        }
    }








}

/// <summary>One non-stacking timed disease per victim; no movement/attack penalty.</summary>

sealed class RuntimePlagueBuff : Buff
{
    readonly float damagePerSecond;
    public RuntimePlagueBuff(float damagePerSecond) { this.damagePerSecond = damagePerSecond; _damagePerSecond = damagePerSecond; _positive = false; }
    float _damagePerSecond;
    int _nextDamageTick;
    [StaticField]
    static int DamageIntervalTicks=>Math.Max(1,(int)MathF.Round(1f/World.TickSeconds));
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Plague")??"Plague";
    protected override void OnBuffAdd()=>_nextDamageTick=Owner.World.Tick+DamageIntervalTicks;
    protected override void OnBuffRemove() { }
    public void Refresh(float duration,float damage,UnitLegacy caster,Ability source)
    {
        if(damage>=_damagePerSecond){_damagePerSecond=damage;Caster=caster;SourceAbility=source;}
        ApplyDuration(Math.Max(duration,RemainingSeconds),Math.Max(duration,RemainingSeconds));
        RefreshExpiration();
    }
    public override void OnTick(float dt)
    {
        while(Owner.Alive&&Owner.World.Tick>=_nextDamageTick)
        {
            _nextDamageTick+=DamageIntervalTicks;
            if(!Owner.Is(Classification.Undead))Owner.TakeDamage(new DamageData
            {Source=Caster,Amount=_damagePerSecond,AttackType=AttackType.Spells,DamageType=DamageType.Magic});
        }
        if(Owner.Alive)base.OnTick(dt);
    }
}
#endregion


#region 小精灵自爆（Adtn）
/// <summary>
/// 小精灵自爆：献祭自己，对 Area 内敌人造成 DataA 伤害 + DataB 驱散。
/// 物编实测 Adtn: DataA=50 DataB=225 Area=300
/// </summary>

public sealed class RuntimeDetonateAbility : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float Damage { get; private set; }
    public float DispelAmount { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshDetonateData()
    {
        int level=Math.Max(1,Level);
        Damage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        DispelAmount=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshDetonateData();
    public override void OnLevelDown()=>RefreshDetonateData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        foreach(UnitLegacy victim in RuntimeSpatialUnitQuery.Around(world,Owner.Pos,radius).Where(unit=>unit.Alive&&!unit.Removed
                    &&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
                    &&Vec2.Dist(Owner.Pos,unit.Pos)<=radius)
                .OrderBy(unit=>unit.SimulationId).ToArray())
        {
            // 自爆同时驱散魔法 buff(原版: 炸掉目标身上的魔法)。
            if(DispelAmount>0)
                foreach(Buff buff in victim.Abilities.OfType<Buff>()
                            .Where(b=>b.AutoDispel&&b.Magic).ToArray())
                    victim.RemoveAbility(buff);
            if(Damage>0)victim.TakeDamage(new DamageData
            {
                Source=Owner,Amount=Damage,
                AttackType=AttackType.Spells,DamageType=DamageType.Magic,
            });
        }
        // 自爆后单位死亡(献祭自身)。
        Owner?.TakeDamage(new DamageData
        {
            Source=Owner,Amount=float.MaxValue,
            AttackType=AttackType.Spells,DamageType=DamageType.Universal,
        });
    }
}
#endregion
