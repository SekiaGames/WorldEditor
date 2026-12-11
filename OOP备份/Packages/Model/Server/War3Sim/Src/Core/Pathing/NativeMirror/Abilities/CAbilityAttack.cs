using System;
namespace ET.StandalonePathing.Abilities;

using Unit;

// FA-AT2：CAbilityAttack 身份骨架（ctor=6f4747f0, 分配器 6f47ab20/ac00, 主更新=6f475eb0→EP-31）
// EngagedTarget/Chase 槽 = src 旧假设（2026-08-30 RE），fresh 对位在 EP-31 重验前只作占位


public partial class CAbilityAttack : CAbility
{
    public const uint VtableVaCAbilityAttack = 0x6f9addbc;
    public override uint VtableVa=>VtableVaCAbilityAttack;
    public override uint ClassTag()=>AbilityLookup.TagAtka; // 47bb70
    // 4747f0 initializes +0x6c/+0x70 to -1 and +0x74 to zero.
    // 5e59f0 reads this target identity directly from the cached Atka ability.
    public NativeListHead Target6c = NativeListHead.Empty;
    // 4e5280 reads the second weak target independently before sleep admission.
    public NativeListHead Target78 = NativeListHead.Empty;

    // 47b8c0, entered by d0013. It clears the inherited bit0 state, then
    // queries Asla with class inheritance and tries startup with counter gate=1.
    public void HandleGuardContinuation(CUnit owner, Action notifyOwner6765f0,
        global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if ((Field20 & 1) != 0)
        {
            Field20 &= ~1;
            notifyOwner6765f0();
        }
        if (AbilityLookup.FindWithClassRelation(owner, AbilityLookup.TagAsla,
            AbilityClassRelation.IsKnownAssignable) is CAbilitySleepAlways sleep)
            sleep.TryStart(owner, true, projection);
    }

    public object? EngagedTarget;       // 接战目标槽（src 假设，FA-U-AT5）
    public object? ChaseTarget;         // 追击槽（src 假设；native=槽位重定位 6f10ef30 + 20-tick 退避 FA-D4）
    public object? RetaliationTarget;   // 反击槽（src 假设）
}
