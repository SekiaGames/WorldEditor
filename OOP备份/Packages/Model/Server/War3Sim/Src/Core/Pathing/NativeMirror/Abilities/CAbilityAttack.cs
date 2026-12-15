namespace ET.StandalonePathing.Abilities;

using System;
using Orders;
using Combat;
using Core;
using Execution;
using Sim;
using Unit;


// FA-AT2：CAbilityAttack 身份骨架（ctor=6f4747f0, 分配器 6f47ab20/ac00, 主更新=6f475eb0→EP-31）
// EngagedTarget/Chase 槽 = src 旧假设（2026-08-30 RE），fresh 对位在 EP-31 重验前只作占位


public partial class CAbilityAttack : CAbility
{
    public const uint VtableVaCAbilityAttack = 0x6f9addbc;
    public override uint VtableVa=>VtableVaCAbilityAttack;
    public override uint ClassTag()=>AbilityLookup.TagAtka; // 47bb70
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

public partial class CAbilityAttack
{
    public FloatMini Data240, Data248;

    public NativeAttackDataTiming.Values NormalizeCombatWeaponData(
        NativeAttackDataTiming.Values data,int sourceField38)
        => NativeAttackDataTiming.Normalize(data,sourceField38,Data240.Value);

    // 47f3ab..47f41c, after descriptor decoding. RefreshCombatData composes
    // this header with the two weapon slots and target reevaluation.
    public void ApplyCombatDataHeader(Func<int,float> readDataFloat,Func<float> readGuardDistance)
    {
        Data240.Value=readDataFloat(0x20);
        Data248.Value=readDataFloat(0x2c);
        GuardDistance278.Value=readGuardDistance();
        // Native re-reads the data source after the configuration lookup.
        if(readDataFloat(0x2c)!=0f)Field20|=0x8000;
        else Field20&=~0x8000;
    }
}

public partial class CAbilityAttack
{
    public FloatMini GuardDistance278, GuardX2a8, GuardY2b0;

    // 40f760: truncate RootAngle, take its signed remainder, convert to radians.
    public static float RootAngle40f760(float configuredDegrees) =>
        CantPathSearchPoint.NativeMultiply(
            NativeRelationClock.NativeIntToFloat(NativeSoftFloat.Truncate(configuredDegrees) % 360),
            BitConverter.UInt32BitsToSingle(0x3c8efa35));

    // 477ee0. 66ea60(owner,0) is exactly the owner+5c bit10000 test.
}
