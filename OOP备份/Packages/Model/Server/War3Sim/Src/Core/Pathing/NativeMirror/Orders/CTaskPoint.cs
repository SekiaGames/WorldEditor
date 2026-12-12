using System;
namespace ET.StandalonePathing.Orders;

#nullable enable



[EnableClass]
public sealed class CTaskPoint : CTask
{
    public const uint NativeVtable = 0x6fa4b714;
    public override uint VtableVa => NativeVtable;

    public static bool IsPointFamilyWord(uint word) => word >= 0xd016b && word <= 0xd0174;
    public float X38;
    public float Y40;
    public float Scalar48;
    public OrderPointData? Point4c;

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

    public bool HasResolvablePoint(Func<int, int, object?> resolveHandle)
    {
        ArgumentNullException.ThrowIfNull(resolveHandle);
        var point = Point4c;
        return point != null && resolveHandle(point.HandleA, point.HandleB) != null;
    }

    public float InstallScalarB0()
    {
        float reduced = ScaleWorldScalar(Scalar48);
        const float floor = 0.49f;
        return float.IsNaN(reduced) || reduced <= floor ? floor : reduced;
    }

    public static float ScaleWorldScalar(float scalar)
    {
        uint bits = BitConverter.SingleToUInt32Bits(scalar);
        int sign = unchecked((int)((bits - 0x03000000u) ^ bits)) >> 31;
        uint underflowMask = unchecked((uint)~sign);
        uint reducedBits = underflowMask & unchecked(bits - 0x02800000u);
        return BitConverter.UInt32BitsToSingle(reducedBits);
    }

    public OrderPointData? TakePointReference()
    {
        var point = Point4c;
        Point4c = null;
        return point;
    }

    public bool BindPointToMover(object mover, Func<int, int, object?> resolveHandle)
    {
        ArgumentNullException.ThrowIfNull(resolveHandle);
        var point = TakePointReference();
        return point != null
            && resolveHandle(point.HandleA, point.HandleB) is PointAgentBinding agent
            && agent.BindExistingMover(mover, resolveHandle);
    }
}
