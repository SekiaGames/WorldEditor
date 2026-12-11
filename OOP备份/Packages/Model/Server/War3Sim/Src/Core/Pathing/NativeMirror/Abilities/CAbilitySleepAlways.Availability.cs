using System;
namespace ET.StandalonePathing.Abilities;



public partial class CAbilitySleepAlways
{
    // Sleep vtables: cc=3dcd40 (true), c4=3e9f70/c8=3ee390 (RET).
    public AbilityAvailabilityServices BindAvailabilityServices(
        global::ET.OpenWC3.CAbilitySleepAlways projection,
        Func<Unit.CUnit?> resolveOwner038ae0,
        Action<Unit.CUnit?> refreshOwner358950) => new()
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
