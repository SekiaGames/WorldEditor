﻿using System;
namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;
using ET.StandalonePathing.Orders;



public partial class COrderPoint : COrder
{
    public override uint VtableVa => 0x6fa4b0c0;

    public float X48;
    public float Y50;
    public OrderPointData? Point54;

    public bool HasPoint => Point54 != null;        // 槽 31 镜像
}



public partial class COrderPoint2 : COrderPoint
{
    public override uint VtableVa => 0x6fa4b154;

    public FloatMini X2 = new();
    public FloatMini Y2 = new();
}



public partial class COrderTarget : COrderPoint
{
    public override uint VtableVa => 0x6fa4b1e8;   // 槽 31=0x6f66e570

    public NativeListHead TargetIds = NativeListHead.Empty;
    public object? Target64;
    public int Field68, Field6c, Field70, Field74;    // ctor=0
    public FloatMini F78;
    public FloatMini F80;

    public bool HasTarget => HasPoint && Target64 != null;    // 槽 31 镜像

    protected static object? ResolveTarget(NativeListHead identity,
        Func<NativeListHead, object?>? resolveTarget)
    {
        if ((identity.First & identity.Last) == -1) return null;
        ArgumentNullException.ThrowIfNull(resolveTarget);
        return resolveTarget(identity);
    }
}



public class COrderTarget2 : COrderTarget
{
    public override uint VtableVa => 0x6fa4b27c;

    public NativeListHead TargetIds2 = NativeListHead.Empty;
}
