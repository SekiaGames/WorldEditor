﻿using System;
namespace ET.OpenWC3;

// RTTI CAbilityWarp (Awrp). Its inherited event slot does not consume smart orders.
// Connector storage/pathing continues through CPaWarp; the unit fields are host projections.


public sealed class CAbilityWarp : Ability
{
    // Live CPaWarp binding projects native +6c. Zero includes exhaustion and
    // an unattached ability; detached host instances cannot query a freed slot.
    public byte ConnectorId { get => WarpState.ConnectorId; set => WarpState.ConnectorId = value; }
    public float HalfWidth { get => WarpState.HalfWidth; internal set => WarpState.HalfWidth = value; }
    public float HalfHeight { get => WarpState.HalfHeight; internal set => WarpState.HalfHeight = value; }
    // 1fb750..1fb8aa resolve this ability family before reading/writing it.
    // UnitLegacy fields remain projections of the connector storage until its full
    // allocation/default-coordinate lifecycle is installed.
    public Vec2 Destination=>ConnectorId!=0&&Owner?.WaygateConfigured==true?Owner.WaygateDestination:default;
    public bool Active=>ConnectorId!=0&&Owner?.WaygateActive==true;
}
