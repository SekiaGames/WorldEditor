using ET.OpenWC3.Pathing;
using System;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeHealAbility(War3ObjectData objects=null) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float HitPointsGained { get; private set; }

    public void RefreshHealData()
    {
        HitPointsGained=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",Math.Max(1,Level),0));
    }

    public override void OnLevelUp()=>RefreshHealData();
    public override void OnLevelDown()=>RefreshHealData();

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target?.Alive==true&&!target.Removed&&Owner.World.AreAllied(Owner,target)
            &&(!target.IsIllusion||(Owner.World.GameplayConfig)
                .IllusionsCanRestoreLife)
            // 529200: missing life must be >= 1, including manual casts.
            &&target.MaxLife-target.Life>=1f&&CheckConfiguredTarget(target)
            // 529200 / 540af0: BhEa reserves the recipient for its caster.
            &&!target.Abilities.OfType<RuntimeHealBuff>().Any(buff=>buff.Caster!=Owner);

    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;
        point=default;
        if(Owner?.World==null||Level<1||IsDisabled||CdRemaining>0
            ||Owner.Mana<ManaCost||Owner.Silenced)return false;
        float range=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(
            Owner.DefaultAcquisitionRange,CastRange,
            Owner.World.ComputerSpellAi(Owner.PlayerId),
            Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        float castRadius=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(CastRange,Owner.CollisionSize);
        float threshold=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(castRadius,castRadius);
        float bestDistance=0,bestRatio=0;
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.InCastRange(Owner,range))
        {
            // 540af0: SHARED_SPELLS is a separate, directional AI gate.
            // It does not restrict explicit player-issued healing orders.
            if(!Owner.World.SharedSpellsQuery(Owner,candidate)
                // 540af0 -> 66eec0 reads the type's cached regenHP, not
                // the recipient's current regeneration or buff modifiers.
                ||candidate.DefaultLifeRegen<0
                ||candidate.IsIllusion&&!(Owner.World.GameplayConfig)
                    .IllusionsGetAutocast
                ||!CheckTarget(candidate,candidate.Pos))continue;
            if(Owner.DistanceTo(candidate)>range)continue;
            Vec2 candidatePoint=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(candidatePoint.X,candidatePoint.Y));
            float ratio=candidate.MaxLife==0?0:ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(
                candidate.Life,candidate.MaxLife);
            // 52b420: inside beats outside; both inside prefer lower life
            // ratio regardless of distance. Both outside prefer nearer.
            // Equality retains the first enumerated candidate.
            bool inside=distance<=threshold,bestInside=bestDistance<=threshold;
            if(target!=null&&(inside==bestInside
                ?(inside?ratio>=bestRatio:distance>=bestDistance):!inside))continue;
            target=candidate;
            bestDistance=distance;bestRatio=ratio;
        }
        if(target==null)return false;
        point=target.Pos;
        return CheckCanUse(target,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>HealSystem.OnEffect(this,target,point);

}



public sealed class RuntimeHealBuff : Buff
{
public RuntimeHealBuff() { _magic=false; }
    public override string Name=>"Heal";
    // CBuffHeal's real +1d8 / +1dc / +330 callbacks return zero.
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    public override void OnAdd()
    {
        base.OnAdd();
        RefreshExpiration(roundUp:true);
    }
    public void Refresh(float duration)
    {
        // 514320 only extends the remaining timer; it does not replace caster.
        if(duration<=RemainingSeconds)return;
        Duration=duration;
        RefreshExpiration(roundUp:true);
    }
}
