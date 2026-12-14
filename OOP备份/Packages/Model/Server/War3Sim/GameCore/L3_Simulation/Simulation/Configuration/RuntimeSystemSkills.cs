using System;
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
    public float Interval { get; internal set; }
    /// <summary>资源点搜索半径(Area)。</summary>
    public float Radius { get; internal set; }
    /// <summary>是否仅采金；通用 Ahar 支持采金和伐木。</summary>
    public bool HarvestsGold { get; internal set; }

    public void RefreshHarvestData()=>HarvestAbilitySystem.RefreshHarvestData(this);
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
    public int GoldAmount=>Math.Max(0,GetLevelInt("DataA",0,0));
    public int LumberAmount=>Math.Max(0,GetLevelInt("DataB",0,0));
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ReturnResourceAbilitySystem.OnEffect(this,target,point);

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
    internal readonly HashSet<UnitLegacy> Revealed=[];
    internal int DetectionPlayer{get;set;}=-1;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int DetectionLevel=>GetLevelInt("DataA",0,0);
    public float Radius=>Math.Max(0,GetLevelFloat("Rng",0,0));
    public override void OnAdd()=>RefreshDetection();
    public override void OnSpawn()=>RefreshDetection();
    public override void OnLevelUp()=>RefreshDetection();
    public override void OnLevelDown()=>RefreshDetection();
    public override void OnDisabledStateChanged()=>RefreshDetection();
    public override void OnDeath()=>ClearDetection();
    public override void OnRemove()=>ClearDetection();
    internal void RefreshDetection()=>DetectAbilitySystem.RefreshDetection(this);
    internal void ClearDetection()=>DetectAbilitySystem.ClearDetection(this);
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
    // Native +30c (6f5637e0) returns active instant-command flags 0x300001.
    // Custom maps may use a PassiveButtons texture for this castable ability.
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int MaximumTargets=>Math.Max(0,GetLevelInt("DataA",0,0));
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable
                :targets;
        }
    }
    public override void OnAdd()
    {
        base.OnAdd();
        OrderId="taunt";
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public bool IsEligibleTarget(UnitLegacy unit)=>TauntAbilitySystem.IsEligibleTarget(this,unit);
    public bool TryAcquireComputerPoint(out Vec2 point)=>TauntAbilitySystem.TryAcquireComputerPoint(this,out point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>TauntAbilitySystem.OnEffect(this,target,point);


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
    public float DamagePerSecond=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float InfectionDuration=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float CloudDuration=>GetLevelFloat("DataC",0,0);
    public float Radius=>Math.Max(0,GetLevelFloat("Area",0,ConfiguredAreaOfEffect));
    public string PlagueUnitRawcode
    {
        get
        {
            string unit=GetLevelString("UnitID",0);
            return string.IsNullOrWhiteSpace(unit)||unit=="-"?"":unit.Length>4?unit[..4]:unit;
        }
    }
    internal War3ObjectData Objects=>objects;
    internal TargetFlags Targets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable
                :targets;
        }
    }
    internal float _timer;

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

}

/// <summary>One non-stacking timed disease per victim; no movement/attack penalty.</summary>

public sealed class RuntimePlagueBuff : Buff
{
    readonly float damagePerSecond;
    public RuntimePlagueBuff(float damagePerSecond) { this.damagePerSecond = damagePerSecond; _positive = false; }
    internal float InitialDamagePerSecond => damagePerSecond;
    internal float DamagePerSecondValue => PlagueBuffSystem.DamagePerSecond(this);
    [StaticField]
    internal static int DamageIntervalTicks=>Math.Max(1,(int)MathF.Round(1f/World.TickSeconds));
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Plague")??"Plague";
    protected override void OnBuffAdd()=>PlagueBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove() { }
    public void Refresh(float duration,float damage,UnitLegacy caster,Ability source)=>
        PlagueBuffSystem.Refresh(this,duration,damage,caster,source);
    internal void RefreshPlagueExpiration()=>RefreshExpiration();
}
#endregion


#region 小精灵自爆（Adtn）
/// <summary>
/// 小精灵自爆：献祭自己，对 Area 内敌人造成 DataA 伤害 + DataB 驱散。
/// 物编实测 Adtn: DataA=50 DataB=225 Area=300
/// </summary>

public sealed class RuntimeDetonateAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float Damage=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float DispelAmount=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable
                :targets;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>DetonateAbilitySystem.OnEffect(this,target,point);

}
#endregion
