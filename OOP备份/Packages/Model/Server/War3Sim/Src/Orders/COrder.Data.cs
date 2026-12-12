﻿namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;



public partial class COrder : CAgentWar3
{
    public COrder() { }
    public COrder(int command, int source = 0) =>
        ET.StandalonePathing.Orders.NativeOrderConstruction.Configure(this, command, source);
    public override uint VtableVa => 0x6fa4b030;   // 槽 31 见子类（Point 族 0x6f66e560 / Target 族 0x6f66e570）

    public int Field24;
    public int Field28;
    public int Flags20 { get => Field20; set => Field20 = value; }
    public NativeListHead NextOrder2c = NativeListHead.Empty;
    public NativeListHead List38 = NativeListHead.Empty;

}
