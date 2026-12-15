namespace ET.StandalonePathing.Abilities;

using System;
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

public partial class CAbilitySleepAlways
{
    // Sleep vtables: cc=3dcd40 (true), c4=3e9f70/c8=3ee390 (RET).
    public AbilityAvailabilityServices BindAvailabilityServices(
        global::ET.OpenWC3.CAbilitySleepAlways projection,
        Func<CUnit?> resolveOwner038ae0,
        Action<CUnit?> refreshOwner358950) => new()
    {
        QueryCc = () => true,
        TransitionE0 = () => HandleAvailabilityE0(projection),
        TransitionE4 = () => HandleAvailabilityE4(projection),
        TransitionC4 = () => { },
        TransitionC8 = () => { },
        ResolveOwner038ae0 = resolveOwner038ae0,
        RefreshOwner358950 = refreshOwner358950
    };

    // vt+e0, 4ed2c0. Cleanup callbacks observe the flags before bit200 is set.
    public void HandleAvailabilityE0(global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if ((Field20 & 0x80) == 0) return;
        projection.SleepCancelVisual();
        projection.SleepClearVisual();
        Field20 |= 0x200;
    }

    // vt+e4, 4f0180. Native calls vt+2f4 twice on the creep path.
    public void HandleAvailabilityE4(global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if ((Field20 & 0x200) != 0
            && (!RequiresFlag100 || (RequiresFlag100 && (Field20 & 0x100) != 0)))
            projection.SleepShowVisual();
        Field20 &= ~0x200;
    }
}

public partial class CAbilitySleepAlways
{
    // 4f9700, event 80261. Nonzero is the native vt+268 result, not an
    // inferred host "enabled" property. Read flags/counter after that call.
    public void Handle80261(global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        int result=global::ET.OpenWC3.CAbilitySleepSystem.SleepQuery268(projection);
        bool wasSet=(Field20&0x400)!=0;
        if(result!=0)
        {
            if(wasSet)return;
            Field20|=0x400;
            if(Counter3c<=0)projection.SleepStart();
        }
        else if(wasSet)
        {
            Field20&=~0x400;
            projection.SleepWake(true,true);
        }
    }

    // 5006c0, event d01a2. Resolve both contexts before changing subscriptions.
    public void HandleD01a2(int previousPlayer,int player,global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if(unchecked((uint)(player-12))<=2)projection.SleepStart();
        else projection.SleepWake(true,false);
    }

    // 508470, base vt+304. A sleeping owner with an attack ability receives
    // 47a2f0; the base class does not perform the creep's restart search.
    public virtual void HandleD01bf(CUnit owner,global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if((Field20&0x80)!=0 && owner.AbilityCache.Atka is CAbilityAttack attack)
            projection.SleepReviewAttack();
    }
}



public sealed partial class CAbilityCreepSleep
{
    public override void HandleD01bf(CUnit owner,global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        base.HandleD01bf(owner,projection);
        if((Field20&0x80)!=0)return;
        object? context=projection.SleepCurrentContext();
        if(context==null||projection.SleepContextTimer(context))return;
        var order=owner.ListOrders;
        if((order.First&order.Last)!=-1 && projection.SleepResolveOrder()!=null)return;
        // 66e650 is a pure gate: +194 equals zero and owner+20 bit1 clear.
        if(owner.ActionState194==0&&(owner.Field20&1)==0)projection.SleepStart();
    }
}

public partial class CAbilitySleepAlways
{
    // 4fa4a0 copies the fixed PE constant b593bc through the FloatMini setter.
    // It does not read this startup delay from DataA or the current level.
    [StaticField]
    public static float InitialDelay => BitConverter.UInt32BitsToSingle(0x3dcccccdu);
    [StaticField]
    public static float ReviewDelay => 2f; // 001be0 ->053b90 ->bb81dc
    [StaticField]
    public static float StartupJitterScale => 3f; // 001c30 ->053b90 ->bb81e0
    public void ResetInitialDelay() => Delay6c.Value=InitialDelay;

    public void Initialize(CUnit owner,int dataKey,global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if(!projection.SleepContextTimer80())Field20|=0x100;
        Field20&=~0x80;
        // 672a90(1), then 6728e0(1): each range is one event word.
        ResetInitialDelay();
        Handle80261(projection);
        // This attempt is unconditional, even if availability already attempted
        // startup. The actual start body applies its own state/disable gates.
        projection.SleepStart();
        global::ET.OpenWC3.CAbilitySleepSystem.SleepScheduleReview(projection, projection.SleepReviewDelay,0xd01bf);
    }
}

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
