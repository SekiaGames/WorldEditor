﻿using System;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;


public partial class COrderTarget
{
    // Host convenience constructor. The native data shape stays COrderTarget;
    // automatic/hold request provenance lives outside it in the attack adapter.
    public COrderTarget(UnitLegacy t,MovementGroup? movementGroup=null,bool autoRetarget=false,bool allowChase=true)
        :this(t?.Pos??default,851983)
    {
        Target=t;
        CommandIdentity=movementGroup?.GroupId??0;
        this.ConfigureTargetRequest(autoRetarget,allowChase);
    }
    internal bool IsFollowOrder;
    public bool PointRequestConfigured;
    public Vec2 PointMoveTarget;
    public MovementGroup? PointGroup;
    public UnitLegacy PointStrategicTarget;
    internal WeakReference<ObjectDataAbility> PointBinding;
    public MovementExecution PointTerminal;
    internal WeakReference<ObjectDataAbility> FollowBinding;
    public bool TargetConfigured;
    public bool TargetAutomatic;
    public bool TargetAllowChase = true;
    internal WeakReference<ObjectDataAbility> _targetBinding;
    // Read-only simulation queries, not native fields or virtual slots.
}
