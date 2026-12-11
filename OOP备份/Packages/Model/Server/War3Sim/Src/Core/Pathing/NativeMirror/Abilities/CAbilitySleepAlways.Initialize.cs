using System;
namespace ET.StandalonePathing.Abilities;

using Unit;


[EnableClass]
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
