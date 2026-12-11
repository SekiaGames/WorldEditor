﻿namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;

// FUN_6f642f00：COrder ctor —— CAgentWar3 基(+0x20=0) + 两个(-1,-1,0)组（FA-CU6/FA-OR5）


public partial class COrder : CAgentWar3
{
    public COrder() { }
    public COrder(int command, int source = 0) =>
        ET.StandalonePathing.Orders.NativeOrderConstruction.Configure(this, command, source);
    public override uint VtableVa => 0x6fa4b030;   // 槽 31 见子类（Point 族 0x6f66e560 / Target 族 0x6f66e570）

    public int Field24;                             // +0x24（ctor=0；宿主在此比对 0xd0050）
    public int Field28;                             // +0x28（ctor=0）
    public int Flags20 { get => Field20; set => Field20 = value; } // same +0x20 slot
    public NativeListHead NextOrder2c = NativeListHead.Empty;  // +0x2c/+0x30：67b410 写下一订单代理
    public NativeListHead List38 = NativeListHead.Empty;    // +0x38（FA-U-OR5）

}
