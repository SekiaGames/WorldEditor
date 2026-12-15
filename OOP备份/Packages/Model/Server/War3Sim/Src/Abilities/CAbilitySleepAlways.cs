using System;
using System.Collections.Generic;
using System.Linq;
using NativeUnit = ET.StandalonePathing.Unit.CUnit;
namespace ET.OpenWC3;

// Asla is intrinsic sleep. The tested native kernel owns its state/counter
// transitions; this adapter projects the live unit and pumps its two timers.


public class CAbilitySleepAlways : Ability
{



    internal NativeUnit _unit
    {
        get => State?.NativeUnit;
        set { if (State is { } state) state.NativeUnit = value; }
    }
    internal UnitSleepState State => EnsureState();
    internal UnitSleepState EnsureState()
    {
        Unit unit = Owner?.EcsUnit;
        if (unit == null) return null;
        return unit.GetComponent<UnitSleepState>() ?? unit.AddComponent<UnitSleepState>();
    }
    internal void SleepSyncOwner() => CAbilitySleepSystem.SyncSleepState(this);
    internal void SleepCancelVisual() => State.VisualAt = double.PositiveInfinity;
    internal void SleepClearVisual() => CAbilitySleepSystem.ClearVisual(this);
    internal void SleepShowVisual() => CAbilitySleepSystem.ShowVisual(this);
    internal void SleepRemoveSelf() { if (State is { } state && !state.Detaching && Owner.Abilities.Contains(this)) Owner.RemoveAbility(this); }
    internal void SleepStart() => CAbilitySleepSystem.TryStartSleeping(this);
    internal void SleepWake(bool check, bool keep) => CAbilitySleepSystem.Wake(this, check, keep);
    internal void SleepReviewAttack() => CAbilitySleepSystem.ReviewAttack(this);
    internal object SleepCurrentContext() => Owner.World;
    internal bool SleepContextTimer(object context) => Owner.World.IsDay;
    internal bool SleepContextTimer80() => Owner.World.IsDay;
    internal object SleepResolveOrder() => Owner.Orders.Queue.FirstOrDefault();
    internal double Now => (Owner?.World?.Tick ?? 0) * (double)World.TickSeconds;


    UnitLegacy FindEnemy() => CAbilitySleepSystem.FindEnemy(this);
    public bool TryStartSleeping() => CAbilitySleepSystem.TryStartSleeping(this);
    internal void ReactOwnerChanged(UnitLegacy owner) => CAbilitySleepSystem.ReactOwnerChanged(this, owner);



    public void NotifyOwnerActionStarted() => CAbilitySleepSystem.Wake(this, true, false);


}



public sealed class CAbilityCreepSleep : CAbilitySleepAlways
{
}
