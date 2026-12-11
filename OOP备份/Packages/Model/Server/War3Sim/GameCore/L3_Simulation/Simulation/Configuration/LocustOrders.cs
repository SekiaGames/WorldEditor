using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;

public sealed class LocustPatrolOrder : COrder
{
    internal MovementExecution _move;
    internal Vec2 point;
    public LocustPatrolOrder(Vec2 point) { this.point = point; }
}

public sealed class LocustAttackOrder : COrder
{
    internal MovementExecution _move;
    internal UnitLegacy owner;
    internal Vec2 casterPos;
    internal float tetherArea;
    internal UnitLegacy target;
    public UnitLegacy Target => target;
    public LocustAttackOrder(UnitLegacy owner, Vec2 casterPos, float tetherArea, UnitLegacy target)
    { this.owner = owner; this.casterPos = casterPos; this.tetherArea = tetherArea; this.target = target; }
}

public sealed class LocustReturnOrder : COrder
{
    internal MovementExecution _move;
    internal UnitLegacy caster;
    public override bool Interruptable => false;
    public LocustReturnOrder(UnitLegacy caster) { this.caster = caster; }
}
