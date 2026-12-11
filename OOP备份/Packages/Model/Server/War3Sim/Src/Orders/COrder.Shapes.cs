﻿using System;
namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;
using ET.StandalonePathing.Orders;

// FA-OR2：FUN_6f643020 = COrderPoint ctor —— 点对象指针 +0x54（0=无点）


public partial class COrderPoint : COrder
{
    public override uint VtableVa => 0x6fa4b0c0;   // 槽 31=0x6f66e560（[+0x54]!=0）

    public float X48;                                // +0x48，订单点 x
    public float Y50;                                // +0x50，订单点 y
    public OrderPointData? Point54;                 // +0x54（ctor=0）

    public bool HasPoint => Point54 != null;        // 槽 31 镜像
}

// FUN_6f642fc0 = COrderPoint2 ctor —— 第二点 +0x58/+0x60


public partial class COrderPoint2 : COrderPoint
{
    public override uint VtableVa => 0x6fa4b154;

    public FloatMini X2 = new();                    // +0x58/+0x5c
    public FloatMini Y2 = new();                    // +0x60/+0x64
}

// FUN_6f6430d0 = COrderTarget ctor（RTTI: COrderTarget ← COrderPoint）—— 身份三元组 +0x58 + 目标指针 +0x64


public partial class COrderTarget : COrderPoint
{
    public override uint VtableVa => 0x6fa4b1e8;   // 槽 31=0x6f66e570

    public NativeListHead TargetIds = NativeListHead.Empty;   // +0x58（身份句柄对+计数，FA-U-OR4）
    public object? Target64;                        // +0x64（0=无目标）
    public int Field68, Field6c, Field70, Field74;    // ctor=0
    public FloatMini F78;                           // +0x78/+0x7c, embedded
    public FloatMini F80;                           // +0x80/+0x84, embedded

    public bool HasTarget => HasPoint && Target64 != null;    // 槽 31 镜像

    // FUN_6f6690e0/6690a0 resolve weak references, not the cached +0x64 pointer.
    // Empty means both identity words are -1, regardless of the third word.
    protected static object? ResolveTarget(NativeListHead identity,
        Func<NativeListHead, object?>? resolveTarget)
    {
        if ((identity.First & identity.Last) == -1) return null;
        ArgumentNullException.ThrowIfNull(resolveTarget);
        return resolveTarget(identity);
    }
}


// FUN_6f643090 = COrderTarget2 ctor —— 第二身份对 +0x88

public class COrderTarget2 : COrderTarget
{
    public override uint VtableVa => 0x6fa4b27c;

    public NativeListHead TargetIds2 = NativeListHead.Empty;  // +0x88
}
