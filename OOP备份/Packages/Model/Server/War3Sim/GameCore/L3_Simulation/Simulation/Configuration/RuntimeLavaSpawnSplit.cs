using System;
namespace ET.OpenWC3.Game;

/// <summary>CBuffLavaMonster split state, snapshotted when the summon is created.</summary>

public sealed class RuntimeLavaSpawnSplit(War3ObjectData objects,float delay,int attackCount,
    float hpFactor,float durationBonus,int generations,float splitDistance,RuntimeLavaMissileSettings missile,TargetFlags targets,int? initialGenerations=null) : Ability
{
    readonly int _initialGenerations=initialGenerations??generations;
    UnitLavaSplit S=>Owner.EcsUnit?.GetComponent<UnitLavaSplit>();
    UnitLavaSplit EnsureState()
    {
        UnitLavaSplit s=S;
        if(s==null)
        {
            var u=Owner.EcsUnit;
            if(u!=null){s=u.GetComponent<UnitLavaSplit>()??u.AddComponent<UnitLavaSplit>();s.GenerationsLeft=generations;}
        }
        return s;
    }
    public bool Attached { get=>S?.Attached??false; set{var s=EnsureState();if(s!=null)s.Attached=value;} }
    public bool Paused { get=>S?.Paused??false; set{var s=EnsureState();if(s!=null)s.Paused=value;} }
    public bool PendingComplete { get=>S?.PendingComplete??false; set{var s=EnsureState();if(s!=null)s.PendingComplete=value;} }
    public bool Splitting { get=>S?.Splitting??false; set{var s=EnsureState();if(s!=null)s.Splitting=value;} }
    UnitLegacy EligibleTarget { get=>S?.EligibleTarget; set{var s=EnsureState();if(s!=null)s.EligibleTarget=value;} }
    public override string Name=>"炎魔分裂";
    public override bool IsPassive=>true;
    public int HitCount { get=>S?.HitCount??0; private set{var s=EnsureState();if(s!=null)s.HitCount=value;} }
    public int RemainingGenerations { get=>S?.GenerationsLeft??generations; private set{var s=EnsureState();if(s!=null)s.GenerationsLeft=value;} }
    public int Generation=>_initialGenerations-RemainingGenerations;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public override void OnAdd(){Attached=true;UpdateColor();}
    public override void OnSpawn(){var s=EnsureState();if(s!=null){s.GenerationsLeft=generations;s.Attached=true;}UpdateColor();}
    void UpdateColor()=>Owner.VertexColorRgba=(Owner.World?.GameplayConfig??War3GameplayConfig.Default)
        .LavaSpawnColor(Generation);
    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData damage)
    {
        EligibleTarget=damage.IsAttack&&target!=null&&target.CanBeTargetedBy(Owner,targets,useHeroSpellRules:true)
            ?target:null;
    }
    public int RequiredHits=>attackCount;
    public void StartSplit()
    {
        Splitting=true;
        War3LavaSpawnSplitTimerOps.Begin(Owner.World,this);
    }
    public override void OnTick(float dt)
    {
        if(!PendingComplete)return;
        PendingComplete=false;
        Complete();
    }
    public override void OnDeath()=>Cancel();
    public override void OnRemove(){Attached=false;Cancel();}
    void Cancel()
    {
        if(Paused)
        {
            Owner.RemoveState(StateModType.InternalPause);
            Owner.RemoveState(StateModType.PauseTimedLife);
            Paused=false;
        }
        Splitting=false;
    }
    internal float FirstPhaseDuration=>delay>1&&Math.Abs(delay-1)>=.001f?delay-1:1;
    void Complete()
    {
        // 5db530 decrements before creating the child; -1 is the unlimited sentinel.
        if(RemainingGenerations!=-1)RemainingGenerations--;
        UpdateColor();
        float life=(Owner.Life+Owner.MaxLife)*(Math.Abs(hpFactor)<.001f?1:hpFactor);
        float remaining=Owner.TimedLifeRemaining;
        float duration=remaining>=0?remaining+durationBonus:0;
        // Native 5db1c0 -> 5e3740 -> 5e37f0 rotates (Area, 0) by the parent facing.
        Vec2 childPosition=Owner.Pos+new Vec2(MathF.Cos(Owner.Facing),MathF.Sin(Owner.Facing))*splitDistance;
        var child=RuntimeAbilityFactory.SpawnSummoned(objects,Owner,Owner.TypeId,childPosition,duration);
        if(child!=null)
        {
            child.Life=Math.Clamp(life,0,child.MaxLife);
            child.AddAbility(new RuntimeLavaSpawnSplit(objects,delay,attackCount,hpFactor,
                durationBonus,RemainingGenerations,splitDistance,missile,targets,_initialGenerations));
            ET.OpenWC3.War3LavaBirthMissileOps.Create(Owner.World,Owner,child,missile);
        }
        Owner.Life=Math.Clamp(life,0,Owner.MaxLife);
        if(remaining>=0)RuntimeAbilityFactory.ApplyTimedLife(objects,Owner,Owner.TimedLifeBuffRawcode,duration);
        HitCount=0;
        Cancel();
    }
}
