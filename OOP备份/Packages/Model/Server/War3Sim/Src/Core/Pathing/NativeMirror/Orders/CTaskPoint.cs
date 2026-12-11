using System;
namespace ET.StandalonePathing.Orders;

#nullable enable

// FUN_6f6749f0 emits a CTaskPoint from a COrderPoint. The order's +0x54
// reference is captured only while its native +8/+0xc handle resolves.


public sealed class CTaskPoint : CTask
{
    public const uint NativeVtable = 0x6fa4b714;
    public override uint VtableVa => NativeVtable;

    // FUN_6f673b30 checks all ten words before clearing current order bit 0x4.
    public static bool IsPointFamilyWord(uint word) => word >= 0xd016b && word <= 0xd0174;
    public float X38;             // +0x38
    public float Y40;             // +0x40
    public float Scalar48;        // +0x48; FUN_6f03f230 installs this at mover+0xb0
    public OrderPointData? Point4c; // +0x4c, refcounted native point reference

    public static CTaskPoint Emit(global::ET.OpenWC3.COrderPoint order, float scalar48,
        Func<int, int, object?> resolveHandle, uint taskWord = 0xd016b)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(resolveHandle);
        var point = order.Point54;
        return new CTaskPoint
        {
            Word30 = taskWord,
            X38 = order.X48,
            Y40 = order.Y50,
            Scalar48 = scalar48,
            Point4c = point != null && resolveHandle(point.HandleA, point.HandleB) != null
                ? point : null,
        };
    }

    // FUN_6f66e590: a point captured earlier may become stale before dispatch.
    public bool HasResolvablePoint(Func<int, int, object?> resolveHandle)
    {
        ArgumentNullException.ThrowIfNull(resolveHandle);
        var point = Point4c;
        return point != null && resolveHandle(point.HandleA, point.HandleB) != null;
    }

    // FUN_6f03f230 bitwise exponent reduction, then max with DAT_6fb593e8.
    // For ordinary positive finite values this is max(Scalar48 / 32, 0.49).
    public float InstallScalarB0()
    {
        float reduced = ScaleWorldScalar(Scalar48);
        const float floor = 0.49f;
        return float.IsNaN(reduced) || reduced <= floor ? floor : reduced;
    }

    // Shared exponent reduction in FUN_6f03f230 and FUN_6f03f3e0.
    public static float ScaleWorldScalar(float scalar)
    {
        uint bits = BitConverter.SingleToUInt32Bits(scalar);
        int sign = unchecked((int)((bits - 0x03000000u) ^ bits)) >> 31;
        uint underflowMask = unchecked((uint)~sign);
        uint reducedBits = underflowMask & unchecked(bits - 0x02800000u);
        return BitConverter.UInt32BitsToSingle(reducedBits);
    }

    // FUN_6f64bb60 clears task+0x4c after passing the point to 6f773720.
    // The caller owns the unit+0x164 binding operation.
    public OrderPointData? TakePointReference()
    {
        var point = Point4c;
        Point4c = null;
        return point;
    }

    // FUN_6f64bb60 -> 6f773720 -> 6f773750 -> 6f119fa0.
    // The native task releases +0x4c even when the point agent has no mover slot.
    public bool BindPointToMover(object mover, Func<int, int, object?> resolveHandle)
    {
        ArgumentNullException.ThrowIfNull(resolveHandle);
        var point = TakePointReference();
        return point != null
            && resolveHandle(point.HandleA, point.HandleB) is PointAgentBinding agent
            && agent.BindExistingMover(mover, resolveHandle);
    }
}
