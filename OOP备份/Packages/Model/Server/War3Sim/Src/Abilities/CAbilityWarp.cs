﻿using System;
namespace ET.OpenWC3;

// RTTI CAbilityWarp (Awrp). Its inherited event slot does not consume smart orders.
// Connector storage/pathing continues through CPaWarp; the unit fields are host projections.


public sealed class CAbilityWarp : Ability
{
        public override string Name=>ObjectData?.GetString("Name","Way Gate")??"Way Gate";
    // Live CPaWarp binding projects native +6c. Zero includes exhaustion and
    // an unattached ability; detached host instances cannot query a freed slot.
    byte _connectorId;
    public byte ConnectorId { get => _connectorId; set => _connectorId = value; }
    public float HalfWidth { get; internal set; }
    public float HalfHeight { get; internal set; }
    // 1fb750..1fb8aa resolve this ability family before reading/writing it.
    // UnitLegacy fields remain projections of the connector storage until its full
    // allocation/default-coordinate lifecycle is installed.
    public Vec2 Destination=>ConnectorId!=0&&Owner?.WaygateConfigured==true?Owner.WaygateDestination:default;
    public bool Active=>ConnectorId!=0&&Owner?.WaygateActive==true;
}
