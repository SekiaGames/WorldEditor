﻿namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;



[EnableClass]
public partial class COrder
{
    public int FieldC = -1;
    public int Field10 = -1;
    public int ReferenceCount4;
    public int RefCount = 1;
    public int Field20;

    public COrder() { }
    public COrder(int command, int source = 0) =>
        ET.StandalonePathing.Orders.NativeOrderConstruction.Configure(this, command, source);

    public int Field24;
    public int Field28;
    public int Flags20 { get => Field20; set => Field20 = value; }
    public NativeListHead NextOrder2c = NativeListHead.Empty;
    public NativeListHead List38 = NativeListHead.Empty;

}
