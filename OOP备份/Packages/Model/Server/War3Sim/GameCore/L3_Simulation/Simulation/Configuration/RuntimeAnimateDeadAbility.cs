using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAnimateDead（AUan，死亡骑士大招）：把阵亡单位本身限时复活到施法者一方，
/// 到期永久死亡。与圣骑士复活(Revive)的区别是：亡灵复活是临时的，且会复活双方尸体（不限友方）。
/// 召唤骷髅是 Necromancer 的通灵(Raise Dead / RuntimeRaiseDeadAbility)，与此技能无关。</summary>


public sealed class RuntimeAnimateDeadAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int MaximumCorpses=>Math.Max(0,GetLevelInt("DataA",0,1));
    public float RaisedDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public bool RaisedInvulnerable=>GetLevelInt("DataB",0,0)!=0;

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null&&Owner?.World!=null
        &&CountEligibleCorpses()>0;

    public int CountEligibleCorpses()
    {
        UnitLegacy owner=Owner;
        if(owner?.World==null||MaximumCorpses<=0)return 0;
        return RuntimeSpatialUnitQuery.CorpsesAround(owner.World,owner.Pos,Math.Max(0,ConfiguredAreaOfEffect)).Count(unit=>IsEligibleCorpse(owner,unit));
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>AnimateDeadAbilitySystem.OnEffect(this,target,point);


    /// <summary>真正复活阵亡单位本身：满血、类型初始魔法、恢复空间占用，
    /// 归属施法者，并赋予限时生命(到期永久死亡)。</summary>
    internal void ReviveCorpse(UnitLegacy owner,UnitLegacy corpse,int level)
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
    internal bool IsEligibleCorpse(UnitLegacy owner,UnitLegacy unit)=>!unit.Removed&&!unit.Alive
        &&!unit.IsIllusion&&!unit.Death.RevivalForbidden
        &&!unit.IsHero&&!unit.IsBuilding
        &&(unit.CorpseCarrier==null||unit.CorpseCarrier.Alive&&!unit.CorpseCarrier.Removed
            &&RuntimeMeatCargoAbility.Accessible(unit,owner)
            &&unit.CorpseCarrier.GetAbility<RuntimeMeatCargoAbility>()?.Corpses.Contains(unit)==true)
        &&Vec2.Dist(owner.Pos,CorpsePoint(unit))<=Math.Max(0,ConfiguredAreaOfEffect);

    internal static Vec2 CorpsePoint(UnitLegacy unit)=>unit.CorpseCarrier?.Pos??unit.Pos;

    internal static float SquaredDistance(Vec2 a,Vec2 b)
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
