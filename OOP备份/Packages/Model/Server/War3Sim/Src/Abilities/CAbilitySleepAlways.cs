using System;
using System.Collections.Generic;
using System.Linq;
using ET.StandalonePathing.Abilities;
using NativeSleep=ET.StandalonePathing.Abilities.CAbilitySleepAlways;
using NativeUnit=ET.StandalonePathing.Unit.CUnit;
using NativeAttack=ET.StandalonePathing.Abilities.CAbilityAttack;
using NativeList=ET.StandalonePathing.Unit.NativeListHead;
namespace ET.OpenWC3;

// Asla is intrinsic sleep. The tested native kernel owns its state/counter
// transitions; this adapter projects the live unit and pumps its two timers.


public class CAbilitySleepAlways : Ability
{
    internal ET.StandalonePathing.Abilities.CAbilitySleepAlways Native { get; }
    public CAbilitySleepAlways():this(new ET.StandalonePathing.Abilities.CAbilitySleepAlways()) { }
    protected CAbilitySleepAlways(ET.StandalonePathing.Abilities.CAbilitySleepAlways native)=>Native=native;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    internal readonly NativeUnit _unit=new();
    internal readonly NativeAttack _attack=new();
    internal Action _removeOrderListener;
    internal readonly List<EntityRef<War3SpecialEffect>> _visuals=new();
    internal UnitSleepState State=>EnsureState();
    internal UnitSleepState EnsureState()
    {
        Unit unit=Owner.EcsUnit;
        if(unit==null)return null;
        return unit.GetComponent<UnitSleepState>()??unit.AddComponent<UnitSleepState>();
    }
    internal void SleepSyncOwner()=>CAbilitySleepSystem.SyncSleepState(this);
    internal bool SleepHasOwnerTimer1d0()=>false;
    internal float SleepScaleBb81e0=>NativeSleep.StartupJitterScale;
    internal float SleepReviewDelay=>NativeSleep.ReviewDelay;
    internal void SleepCancelVisual()=>State.VisualAt=double.PositiveInfinity;
    internal void SleepClearVisual()=>CAbilitySleepSystem.ClearVisual(this);
    internal void SleepShowVisual()=>CAbilitySleepSystem.ShowVisual(this);
    internal void SleepRemoveSelf(){if(!State.Detaching&&Owner.Abilities.Contains(this))Owner.RemoveAbility(this);}
    internal void SleepStart()=>CAbilitySleepSystem.TryStartSleeping(this);
    internal void SleepWake(bool check,bool keep)=>CAbilitySleepSystem.Wake(this,check,keep);
    internal void SleepReviewAttack()=>CAbilitySleepSystem.ReviewAttack(this);
    internal object SleepCurrentContext()=>Owner.World;
    internal bool SleepContextTimer(object context)=>Owner.World.IsDay;
    internal bool SleepContextTimer80()=>Owner.World.IsDay;
    internal object SleepResolveOrder()=>Owner.Orders.Queue.FirstOrDefault();
    internal AbilityAvailabilityServices SleepBindAvailability()=>Native.BindAvailabilityServices(this,()=>_unit,_=>{});
    internal double Now=>(Owner?.World?.Tick??0)*(double)World.TickSeconds;
    public override void OnAdd(){Native.ResetInitialDelay();CAbilitySleepSystem.InitializeWorld(this);}
    public override void OnSpawn()=>CAbilitySleepSystem.InitializeWorld(this);
    UnitLegacy FindEnemy()=>CAbilitySleepSystem.FindEnemy(this);
    public bool TryStartSleeping()=>CAbilitySleepSystem.TryStartSleeping(this);
    internal void ReactOwnerChanged(UnitLegacy owner)=>CAbilitySleepSystem.ReactOwnerChanged(this,owner);
    public override void OnTick(float dt){base.OnTick(dt);CAbilitySleepSystem.OnTick(this,dt);}
    public override void OnDisabledStateChanged()=>CAbilitySleepSystem.OnDisabledStateChanged(this);
    public override void OnLevelUp()=>OnDisabledStateChanged();
    public override void OnLevelDown()=>OnDisabledStateChanged();
    public override void OnOwnerActionStarted()=>CAbilitySleepSystem.Wake(this,true,false);
    public override void ModifyIncomingDamage(ref DamageData damage)=>CAbilitySleepSystem.ModifyIncomingDamage(this,ref damage);
    public override void OnDeath(){CAbilitySleepSystem.Cleanup(this);base.OnDeath();}
    public override void OnRemove()=>CAbilitySleepSystem.Cleanup(this);
}



public sealed class CAbilityCreepSleep : CAbilitySleepAlways
{
    public CAbilityCreepSleep():base(new ET.StandalonePathing.Abilities.CAbilityCreepSleep()) { }
}
