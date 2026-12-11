using System;
namespace ET.StandalonePathing.Abilities;

using Unit;

#nullable enable



public partial class CAbility
{
    public int Counter40 { get => D[0x10]; set => D[0x10] = value; }

    // 3e9fa0: signed transition tests after wrapping x86 ADD.
    public void AddAvailabilityCounter(bool affectCounter40, int amount, AbilityAvailabilityServices services)
    {
        if (!services.QueryCc()) return;
        int before = Counter3c;
        Counter3c = unchecked(before + amount);
        if (before <= 0 && Counter3c > 0)
        {
            services.TransitionE0();
            Field20 &= ~2;
            services.TransitionC4();
        }
        if (affectCounter40) Counter40 = unchecked(Counter40 + amount);
        RefreshAvailability(services);
    }

    // 3ee3c0: +40 changes before +3c and the transition callbacks.
    public void SubtractAvailabilityCounter(bool affectCounter40, int amount, AbilityAvailabilityServices services)
    {
        if (!services.QueryCc()) return;
        if (affectCounter40) Counter40 = unchecked(Counter40 - amount);
        int before = Counter3c;
        Counter3c = unchecked(before - amount);
        if (before > 0 && Counter3c <= 0)
        {
            services.TransitionE4();
            var owner = QueryUnit30 ?? services.ResolveOwner038ae0();
            if (owner == null) throw new InvalidOperationException("3ee3c0 requires a live owner on the zero transition");
            if ((owner.Flag5c & 4) != 0)
            {
                Field20 |= 2;
                services.TransitionC8();
            }
        }
        RefreshAvailability(services);
    }

    // 3e4860 deliberately queries the handle even with a cached +30 owner.
    public void RefreshAvailability(AbilityAvailabilityServices services)
    {
        RefreshAvailability(services.ResolveOwner038ae0,services.RefreshOwner358950);
    }

    public void RefreshAvailability(Func<CUnit?> resolveOwner038ae0,Action<CUnit?> refreshOwner358950)
    {
        if (resolveOwner038ae0() == null) return;
        refreshOwner358950(QueryUnit30 ?? resolveOwner038ae0());
    }
}



public struct AbilityAvailabilityServices
{
    public Func<bool> QueryCc;
    public Action TransitionE0;
    public Action TransitionE4;
    public Action TransitionC4;
    public Action TransitionC8;
    public Func<CUnit?> ResolveOwner038ae0;
    public Action<CUnit?> RefreshOwner358950;
}
