using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// 牧师治疗（Ahea）：单位目标即时治疗；healon/healoff 自动施法使用
/// 原版范围内按生命比例选目标，范围外按距离选择接近目标。
/// </summary>


public sealed class RuntimeHealAbility(War3ObjectData objects=null) : Ability
{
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

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point)||HitPointsGained<=0)return;
        float before=target.Life;
        float amount=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(HitPointsGained,
            target.Ethereal?Owner.World.GameplayConfigOrNull?.EtherealHealBonus??1f:1f);
        target.Life=Math.Min(target.MaxLife,target.Life+amount);
        // 530130 sets Cool + 0.01 before initializing BhEa for 1 + that value.
        CdRemaining=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(Cooldown,.01f);
        float duration=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(CdRemaining,1f);
        var marker=target.GetAbility<RuntimeHealBuff>();
        if(marker!=null)marker.Refresh(duration);
        else
        {
            marker=new RuntimeHealBuff {Caster=Owner,SourceAbility=this,Duration=duration};
            var data=objects?.GetBuff("BhEa");
            if(data!=null)marker.BindBuffObjectData("BhEa",data,Math.Max(1,Level),Owner,this);
            else marker.BindObjectData("BhEa",ObjectData,Math.Max(1,Level));
            marker.Duration=duration;
            target.AddAbility(marker);
        }
        {}
    }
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
