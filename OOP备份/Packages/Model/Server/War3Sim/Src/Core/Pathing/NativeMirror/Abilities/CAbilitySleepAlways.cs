using System;
namespace ET.StandalonePathing.Abilities;

using Orders;
using Sim;
using Unit;
using ET.OpenWC3;

// RTTI CAbilitySleepAlways, ctor 4d8b10. This is Asla, not the castable
// CAbilitySleep spell. Data/race, attack selection and world effects are services.


public partial class CAbilitySleepAlways : CAbility
{
    public override uint VtableVa => 0x6f9de204;
    public override uint ClassTag() => AbilityLookup.TagAsla;
    protected virtual bool RequiresFlag100 => false; // vt+2f4, 5083f0
    public FloatMini Delay6c;
    public AgentTimer Timer74 = new(), Timer88 = new();
    public int Field9c, FieldA0, FieldA4, FieldA8;

    // 4e5280. Null attack cache bypasses attack-specific checks; weak identity
    // checks use both words, not a cached target pointer or IsCreepGuard.
    public bool CanStart(CUnit owner, global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if ((owner.Flag5c & 0x100) != 0 || (Field20 & 0x80) != 0 || (Field20 & 0x400) == 0) return false;
        if (RequiresFlag100 && (Field20 & 0x100) == 0) return false;
        if (!projection.SleepAllowsOwner() && owner.Field58 != 12) return false;
        if (owner.AbilityCache.Atka is CAbilityAttack attack)
        {
            if ((attack.Target6c.First & attack.Target6c.Last) != -1
                || (attack.Target78.First & attack.Target78.Last) != -1) return false;
            if (projection.SleepAcquire(attack)) return false;
            if ((attack.Field20 & 0x400) != 0) return false;
        }
        return !projection.SleepHasBDoT();
    }

    // 5076c0. Return value is a managed observation of whether startup happened;
    // the native function is void. The +74 timer's world pump remains external.
    public bool TryStart(CUnit owner, bool checkDisableCounter, global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if (checkDisableCounter && Counter3c > 0 || !CanStart(owner, projection)) return false;
        if (projection.SleepHasOwnerTimer1d0()) return false;
        Field20 |= 0x80;
        // 64be40(0) only increments this counter; its optional first-transition
        // callback is gated by a nonzero argument and is absent on this path.
        unchecked { owner.CounterEc++; }
        CAbility? hide=null, shadowMeld=null, permanentInvisible=null, persistentInvisible=null, detection=null;
        SubtractAvailabilityCounter(false, 1, projection.SleepBindAvailability());
        projection.SleepSyncOwner();
        float jitter = CantPathSearchPoint.NativeMultiply(projection.SleepSampleJitter(), projection.SleepScaleBb81e0);
        projection.SleepScheduleVisual(CantPathSearchPoint.NativeAdd(Delay6c.Value, jitter), 0xd01c1);
        return true;
    }
}

// RTTI CAbilityCreepSleep -> CAbilitySleepAlways; ctor 4d7fa0.


public sealed partial class CAbilityCreepSleep : CAbilitySleepAlways
{
    public override uint VtableVa => 0x6f9de528;
    public override uint ClassTag() => AbilityClassRelation.TagACsp;
    protected override bool RequiresFlag100 => true; // 5083e0
}

// Explicit dependencies of 4e5280/5076c0. Names retain their native addresses

