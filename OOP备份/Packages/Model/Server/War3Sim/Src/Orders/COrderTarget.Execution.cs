﻿using System;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;


[EnableClass]
public partial class COrderTarget
{
    // Host convenience constructor. The native data shape stays COrderTarget;
    // automatic/hold request provenance lives outside it in the attack adapter.
    public COrderTarget(UnitLegacy t,MovementGroup movementGroup=null,bool autoRetarget=false,bool allowChase=true)
        :this(t?.Pos??default,851983)
    {
        Target=t;
        CommandIdentity=movementGroup;
        this.ConfigureTargetRequest(autoRetarget,allowChase);
    }
    internal bool IsFollowOrder;
    public bool PointRequestConfigured;
    public Vec2 PointMoveTarget;
    public MovementGroup PointGroup;
    public UnitLegacy PointStrategicTarget;
    internal WeakReference<CAbilityMove> PointBinding;
    public MovementExecution PointTerminal;
    internal WeakReference<CAbilityMove> FollowBinding;
    public bool TargetConfigured;
    public bool TargetAutomatic;
    public bool TargetAllowChase = true;
    internal WeakReference<CAbilityAttack> _targetBinding;
    public bool AllowsChase=>!TargetConfigured||TargetAllowChase;
    public CAbilityAttack BoundAttack
    {
        get
        {
            return _targetBinding!=null&&_targetBinding.TryGetTarget(out var owner)&&owner.OwnsTargetOrder(this)?owner:null;
        }
    }
    // Read-only simulation queries, not native fields or virtual slots.
    public bool AutoRetarget=>TargetAutomatic;
    public bool TargetBecameUnreachable=>BoundAttack is { TargetBecameUnreachable:true };
    public MovementExecution ActiveChase=>BoundAttack is CAbilityAttack source?source.ChaseFor(this):null;
}
