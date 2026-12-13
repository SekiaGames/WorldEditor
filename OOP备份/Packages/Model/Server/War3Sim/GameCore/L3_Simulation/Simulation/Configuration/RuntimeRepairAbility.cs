using ET.OpenWC3.Pathing;
namespace ET.OpenWC3.Game;

/// <summary>Arep: manual/autocast repair entry. The sustained work order is owned by JASS construction runtime.</summary>


public sealed class RuntimeRepairAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public RuntimeRepairAbility(){ AutoCastPreemptsOrders = false; }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>CanRepairTarget(target,1f)
        ||Level>0&&!IsDisabled&&target?.State.RepairDisabled!=true
            &&Owner?.World?.SceneJass?.CanPlayerResumeConstruction(Owner,target)==true
            &&CheckConfiguredTarget(target);
    internal bool CanContinueRepairTarget(UnitLegacy target)=>CanRepairTarget(target,.01f);
    bool CanRepairTarget(UnitLegacy target,float minimumMissingLife)=>
        Level>0&&!IsDisabled&&Owner?.Alive==true&&target?.Alive==true
        &&(target.IsBuilding||target.Identity.Is(Classification.Mechanical))
        &&!target.Removed&&Owner.World?.AreAllied(Owner,target)==true
        &&!target.State.RepairDisabled
        &&(!target.IsBuilding||target.Abilities.Get<ConstructionProgress>()==null)
        &&target.MaxLife-target.Life>=minimumMissingLife
        &&CheckConfiguredTarget(target);

    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>base.CheckCanUse(target,point)
        &&Owner.World?.SceneJass?.CanStartPlayerRepair(Owner,target)==true;

    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;
        point=default;
        World world=Owner?.World;
        if(world==null)return false;
        float range=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(
            Owner.DefaultAcquisitionRange,CastRange,
            world.ComputerSpellAi(Owner.PlayerId),
            Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        using var query=RuntimeSpatialUnitQuery.RentAround(world,Owner.Pos,
            range+Owner.CollisionSize+world.MaximumCollisionRadiusForQuery());
        Vec2 center=world.MovementBatch.PredictedObjectPoint(Owner);
        float bestDistance=0;
        foreach(UnitLegacy candidate in query.Units)
        {
            // Manual Repair can continue a human foundation. Do not widen the
            // existing automatic repair scan as a side effect of that admission.
            if(candidate.GetAbility<ConstructionProgress>()!=null
                ||!CheckTarget(candidate,candidate.Pos)||world.SceneJass?.CanStartPlayerRepair(Owner,candidate)!=true
                ||candidate.DefaultLifeRegen<0
                ||!world.SharedSpellsQuery(Owner,candidate)
                ||candidate.IsIllusion&&!(world.GameplayConfig).IllusionsGetAutocast
                ||Owner.DistanceTo(candidate)>range)continue;
            Vec2 candidatePoint=world.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(candidatePoint.X,candidatePoint.Y));
            // Repair +464=40a030 always returns one: nearest wins; ties
            // preserve the original enumeration order.
            if(target!=null&&distance>=bestDistance)continue;
            target=candidate;bestDistance=distance;
        }
        if(target==null)return false;
        point=target.Pos;
        return true;
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(CheckTarget(target,point))
            Owner.World?.Publish(new War3RepairOrderRequest { Worker = Owner, Target = target });
    }
}
