using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAnimateDead（AUan，死亡骑士大招）：把阵亡单位本身限时复活到施法者一方，
/// 到期永久死亡。与圣骑士复活(Revive)的区别是：亡灵复活是临时的，且会复活双方尸体（不限友方）。
/// 召唤骷髅是 Necromancer 的通灵(Raise Dead / RuntimeRaiseDeadAbility)，与此技能无关。</summary>


public sealed class RuntimeAnimateDeadAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int MaximumCorpses { get; private set; }
    public float RaisedDuration { get; private set; }
    public bool RaisedInvulnerable { get; private set; }

    public void RefreshAnimateDeadData()
    {
        int level=Math.Max(1,Level);
        // 物编 AUan 实测 DataA1~4 = 6(复活尸体数上限, 恒定),
        // Dur1~4 = 40/120/120/120(复活持续时间, 逐级递增), 均非零。
        // -> fallback 改中性值(计数语义=1, 时长语义=0)行为不变;
        //    物编缺字段时表现为"复活 1 具/立即消失" + [物编缺字段] 日志,
        //    而旧的 6/40 无论技能等级是多少都返回同一个数, 恰好掩盖配置问题。
        //    计数用 1 而非 0: 0 会让CountEligibleCorpses 直接早退, 连诊断路径都走不到。
        MaximumCorpses=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,1));
        RaisedDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        RaisedInvulnerable=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,0)!=0;
    }

    public override void OnLevelUp()=>RefreshAnimateDeadData();
    public override void OnLevelDown()=>RefreshAnimateDeadData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null&&Owner?.World!=null
        &&CountEligibleCorpses()>0;

    public int CountEligibleCorpses()
    {
        UnitLegacy owner=Owner;
        if(owner?.World==null||MaximumCorpses<=0)return 0;
        return RuntimeSpatialUnitQuery.CorpsesAround(owner.World,owner.Pos,Math.Max(0,ConfiguredAreaOfEffect)).Count(unit=>IsEligibleCorpse(owner,unit));
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        UnitLegacy owner=Owner;
        if(owner?.World==null||MaximumCorpses<=0)return;
        int level=Math.Max(1,Level);
        UnitLegacy[] corpses=RuntimeSpatialUnitQuery.CorpsesAround(owner.World,owner.Pos,Math.Max(0,ConfiguredAreaOfEffect))
            .Where(unit=>IsEligibleCorpse(owner,unit))
            // 4d21f0 records effective unit level, squared distance and unit id;
            // 49db70 sorts higher levels first, then direct before cargo,
            // then nearer, then newer ids.
            .OrderByDescending(unit=>Math.Clamp(unit.TypeLevel,0,owner.World.GameplayConfigOrNull?.MaxUnitLevel??20))
            .ThenBy(unit=>unit.CorpseCarrier!=null)
            .ThenBy(unit=>SquaredDistance(owner.Pos,CorpsePoint(unit)))
            .ThenByDescending(unit=>unit.SimulationId)
            .Take(MaximumCorpses).ToArray();
        foreach(UnitLegacy corpse in corpses)
            ReviveCorpse(owner,corpse,level);
    }

    /// <summary>真正复活阵亡单位本身：满血、类型初始魔法、恢复空间占用，
    /// 归属施法者，并赋予限时生命(到期永久死亡)。</summary>
    void ReviveCorpse(UnitLegacy owner,UnitLegacy corpse,int level)
    {
        if(corpse.CorpseCarrier is UnitLegacy carrier
            &&carrier.GetAbility<RuntimeMeatCargoAbility>()?.ReleaseForRevival(corpse)!=true)return;
        // Same native corpse callback as AHre: resolve before restoring presence.
        owner.World.ResolveUnitPositionBeforeRevive(corpse);
        corpse.Flags&=~UnitFlags.Dead;
        corpse.ResetDeathState();
        corpse.Life=corpse.MaxLife;
        // 4c8fa0 calls 67cec0 for the corpse type's initial mana, not max mana.
        corpse.Mana=Math.Clamp(corpse.Health.InitialMana,0,corpse.MaxMana);
        owner.World.RestoreUnitSpatialAfterRevive(corpse);
        // Original 4be9c0 selects the caster's owner for either side's corpse.
        corpse.PlayerId=owner.PlayerId;
        corpse.Team=owner.Team;
        if(RaisedInvulnerable)
            corpse.AddAbility(new RuntimeAnimatedDeadInvulnerabilityBuff
            {
                Caster=owner,SourceAbility=this,Duration=RaisedDuration,
                Permanent=RaisedDuration<=0
            });
        // 4c909c sets +5c bit80000000 and +248 bit4. Native IsUnitType's
        // 1daf80 table maps bit4 to Summoned (10), Undead (14) is bit2.
        corpse.Classifications|=Classification.Summoned;
        corpse.IsAnimatedDead=true;
        // 亡灵复活单位专属视觉: 绿色幽灵色调 + 半透明。渲染层用 VertexColorRgba 高字节作实例
        // 透明度(见 Presentation.DrawAnimated 的 instanceColor), 经 Mdx 片元着色器
        // texel*uInstanceColor 实现逐单位套色, 无需改动渲染器。字节序: byte0=R byte1=G byte2=B byte3=A。
        corpse.VertexColorRgba=0x8070FF70u;
        EventBus.Fire(owner.World, new EventContext
        {
            Event=GameEvent.UnitRevived,Source=owner,Target=corpse,
            TriggerUnit=corpse,TriggerPlayerId=corpse.PlayerId
        });
        // 限时亡灵: 到期永久死亡(复用通用限时生命机制 BTLF)。
        if(RaisedDuration>0)
            RuntimeAbilityFactory.ApplyTimedLife(objects,corpse,"BTLF",RaisedDuration);
    }

    // Same native 4d21f0 dead-bit gate as Resurrection, including dying models.
    bool IsEligibleCorpse(UnitLegacy owner,UnitLegacy unit)=>!unit.Removed&&!unit.Alive
        &&!unit.IsIllusion&&!unit.Death.RevivalForbidden
        &&!unit.IsHero&&!unit.IsBuilding
        &&(unit.CorpseCarrier==null||unit.CorpseCarrier.Alive&&!unit.CorpseCarrier.Removed
            &&RuntimeMeatCargoAbility.Accessible(unit,owner)
            &&unit.CorpseCarrier.GetAbility<RuntimeMeatCargoAbility>()?.Corpses.Contains(unit)==true)
        &&Vec2.Dist(owner.Pos,CorpsePoint(unit))<=Math.Max(0,ConfiguredAreaOfEffect);

    static Vec2 CorpsePoint(UnitLegacy unit)=>unit.CorpseCarrier?.Pos??unit.Pos;

    static float SquaredDistance(Vec2 a,Vec2 b)
    {
        float dx=ET.StandalonePathing.Core.NativeSoftFloat.Add(a.X,-b.X);
        float dy=ET.StandalonePathing.Core.NativeSoftFloat.Add(a.Y,-b.Y);
        return ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dx,dx),
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dy,dy));
    }
}

// Own a state reference so removal/death cannot erase another invulnerability source.


public sealed class RuntimeAnimatedDeadInvulnerabilityBuff : Buff
{
public RuntimeAnimatedDeadInvulnerabilityBuff() { _magic=false; }
    public override string Name=>"操纵死尸无敌";
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd()=>Owner.AddState(StateModType.Invulnerable);
    protected override void OnBuffRemove()=>Owner.RemoveState(StateModType.Invulnerable);
}
