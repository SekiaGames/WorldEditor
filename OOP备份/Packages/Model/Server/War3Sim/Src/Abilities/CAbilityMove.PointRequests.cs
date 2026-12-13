﻿using System;

namespace ET.OpenWC3.Pathing;


public sealed partial class CAbilityMove
{
    internal static Vec2 RequestMoveTarget(COrderTarget command)=>PointRequestRegistry.MoveTargetOf(command);
    internal static MovementGroup? RequestGroup(COrderTarget command)=>PointRequestRegistry.GroupOf(command);
    internal static UnitLegacy RequestStrategicTarget(COrderTarget command)=>PointRequestRegistry.StrategicTargetOf(command);
    internal static MovementExecution RequestTerminal(COrderTarget command)=>PointRequestRegistry.TerminalOf(command);
    internal void BindPointRequest(COrderTarget command)=>PointRequestRegistry.Bind(command,this);
    internal void RecordPointTerminal(COrderTarget command,MovementExecution terminal)=>PointRequestRegistry.RecordTerminal(command,terminal);
}
