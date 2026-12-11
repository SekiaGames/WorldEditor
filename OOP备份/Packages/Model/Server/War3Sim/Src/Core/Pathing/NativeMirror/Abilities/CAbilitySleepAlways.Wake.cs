using System;
namespace ET.StandalonePathing.Abilities;

using Unit;



public partial class CAbilitySleepAlways
{
    // 4e53a0 does not consult Counter3c or flag400.
    public bool CanWake(CUnit owner) => (owner.Flag5c & 0x100) == 0 && (Field20 & 0x80) != 0;

    // 509200, vt+300. Boolean return is a managed observation only.
    public bool TryWake(CUnit owner, bool checkDisableCounter, bool keepAbility, global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if (checkDisableCounter && Counter3c > 0) return false;
        float remaining = global::ET.OpenWC3.CAbilitySleepSystem.SleepRemainingReview(projection);
        // Original UCOMISS/LAHF skips rearm only for ordered equality.
        if (remaining != projection.SleepReviewDelay)
        {
            global::ET.OpenWC3.CAbilitySleepSystem.SleepCancelReview(projection);
            global::ET.OpenWC3.CAbilitySleepSystem.SleepScheduleReview(projection, projection.SleepReviewDelay, 0xd01bf);
        }
        if (!CanWake(owner)) return false;
        Field20 &= ~0x80;
        // 677040(1): decrement first, notify only on the zero transition.
        unchecked { owner.CounterEc--; }
        projection.SleepSyncOwner(); // arguments 0,0,0,0
        AddAvailabilityCounter(false, 1, projection.SleepBindAvailability());
        CAbility? hide=null, shadowMeld=null, permanentInvisible=null, persistentInvisible=null, detection=null;
        // 4ff9f0: cancel +74 before clearing visual instances.
        projection.SleepCancelVisual();
        projection.SleepClearVisual();
        if (!keepAbility && !global::ET.OpenWC3.CAbilitySleepSystem.SleepRetainAbility(projection)) projection.SleepRemoveSelf();
        return true;
    }

    // Base 4ffa40/5006b0 are true no-ops, unlike the creep overrides.
    public virtual void HandleD01d5(CUnit owner, global::ET.OpenWC3.CAbilitySleepAlways projection) { }
    public virtual void HandleD01d6(CUnit owner, global::ET.OpenWC3.CAbilitySleepAlways projection) { }
}



public sealed partial class CAbilityCreepSleep
{
    public override void HandleD01d5(CUnit owner, global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        Field20 &= ~0x100; // 4ffa20, before calling vt+300(1,0)
        TryWake(owner, true, false, projection);
    }

    public override void HandleD01d6(CUnit owner, global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        Field20 |= 0x100; // 5006a0, before 5076c0(1)
        TryStart(owner, true, projection);
    }
}
