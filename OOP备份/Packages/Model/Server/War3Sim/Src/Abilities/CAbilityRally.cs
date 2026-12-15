﻿namespace ET.OpenWC3;

// RTTI CAbilityRally. COrderTarget owns command data; this unit ability owns
// dispatch/selection. CRallyPoint stores saved XY; subscriptions still use host adapters.


public sealed class CAbilityRally : Ability
{
    public CAbilityRally() { _isPassiveOverride = true; }
    public uint Flags20 { get => RallyState.Flags20; set => RallyState.Flags20 = value; }
    public static COrderTarget CreateRequest(Vec2 point,object widget=null,int source=0)=>
        new(point,851980,source){Target64=widget,EventTargetKind=widget is UnitLegacy?EventTargetKind.UnitLegacy
            :widget==null?EventTargetKind.Point:EventTargetKind.Destructable};
    internal static bool IsRallyRequest(COrder order)=>order?.Field24==851980;

    // 407740/409aa0, ordinary (no region descriptor) selection. Built-in smart
    // selection is still external; the explicit rally entry uses d000c.
    public bool Apply(COrder command) => CAbilityRallySystem.Apply(this, command);
}
