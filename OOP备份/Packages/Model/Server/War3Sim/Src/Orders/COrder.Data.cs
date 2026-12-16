namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;
using ET.OpenWC3.Pathing;

[EnableClass]
public partial class COrder
{
    internal COrderState _state = new();

    public int FieldC { get => _state.FieldC; set => _state.FieldC = value; }
    public int Field10 { get => _state.Field10; set => _state.Field10 = value; }
    public int ReferenceCount4 { get => _state.ReferenceCount4; set => _state.ReferenceCount4 = value; }
    public int RefCount { get => _state.RefCount; set => _state.RefCount = value; }
    public int Field20 { get => _state.Field20; set => _state.Field20 = value; }
    public int Field28 { get => _state.Field28; set => _state.Field28 = value; }
    public int Flags20 { get => Field20; set => Field20 = value; }
    public NativeListHead NextOrder2c { get => _state.NextOrder2c; set => _state.NextOrder2c = value; }
    public NativeListHead List38 { get => _state.List38; set => _state.List38 = value; }
    public int Field24 { get => _state.Field24; set => _state.Field24 = value; }
    public COrderSpecialKind SpecialKind { get => _state.SpecialKind; set => _state.SpecialKind = value; }
    public float RootAngle { get => _state.RootAngle; set => _state.RootAngle = value; }
    internal MovementExecution LocustMove { get => _state.LocustMove; set => _state.LocustMove = value; }
    internal Vec2 LocustPoint { get => _state.LocustPoint; set => _state.LocustPoint = value; }
    internal UnitLegacy LocustOwner { get => _state.LocustOwner; set => _state.LocustOwner = value; }
    internal Vec2 LocustCasterPos { get => _state.LocustCasterPos; set => _state.LocustCasterPos = value; }
    internal float LocustTetherArea { get => _state.LocustTetherArea; set => _state.LocustTetherArea = value; }
    internal UnitLegacy LocustTarget { get => _state.LocustTarget; set => _state.LocustTarget = value; }
    internal UnitLegacy LocustCaster { get => _state.LocustCaster; set => _state.LocustCaster = value; }

    public COrder() { }
    public COrder(int command, int source = 0) =>
        ET.StandalonePathing.Orders.NativeOrderConstruction.Configure(this, command, source);
}
