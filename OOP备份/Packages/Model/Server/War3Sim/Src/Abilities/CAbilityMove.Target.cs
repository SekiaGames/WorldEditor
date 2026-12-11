﻿using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NativeRange=ET.StandalonePathing.Combat.TargetRange;
using WorldPt=ET.StandalonePathing.Core.WorldPt;

namespace ET.OpenWC3.Pathing;


public sealed partial class CAbilityMove
{

    public static COrderTarget CreateSmartTarget(UnitLegacy target,bool isRallyMove=false)
    {
        var command=new COrderTarget(target?.Pos??default,851971)
            {Target=target,EventTargetKind=EventTargetKind.UnitLegacy,IsRallyMove=isRallyMove};
        command.IsFollowOrder = true;
        return command;
    }
    internal static CAbilityMove FollowAbility(COrderTarget command)=>
        command.FollowBinding!=null&&command.FollowBinding.TryGetTarget(out var ability)?ability:null;
    public void ReactFollowTargetHidden(UnitLegacy source) => CAbilityMoveSystem.ReactFollowTargetHidden(this, source);
    public void ReactFollowTargetOwnerChanged(UnitLegacy source) => CAbilityMoveSystem.ReactFollowTargetOwnerChanged(this, source);
    internal void BeginFollow(COrderTarget command) => CAbilityMoveSystem.BeginFollow(this, command);
    internal COrder ExecuteFollow(COrderTarget command, float dt) => CAbilityMoveSystem.ExecuteFollow(this, command, dt);
    internal void EndFollow(COrderTarget command, bool interrupted) => CAbilityMoveSystem.EndFollow(this, command, interrupted);

    [AllowEntityMember]
    UnitAbilityFollowState _followFallback = new();
    UnitAbilityFollowState ExistingFollowState => Owner == null ? null : Owner.EcsUnit?.GetComponent<UnitAbilityFollowState>();
    UnitAbilityFollowState EnsureFollowState()
    {
        UnitAbilityFollowState state = ExistingFollowState;
        if (state != null) return state;
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        if (unit == null) return null;
        state = unit.AddComponent<UnitAbilityFollowState>();
        state.FollowCommand = _followFallback.FollowCommand;
        state.FollowTarget = _followFallback.FollowTarget;
        state.FollowMovement = _followFallback.FollowMovement;
        state.FollowFootprint = _followFallback.FollowFootprint;
        state.FollowKeepsTarget = _followFallback.FollowKeepsTarget;
        state.FollowMobileTarget = _followFallback.FollowMobileTarget;
        state.FollowAtRange = _followFallback.FollowAtRange;
        state.FollowPointFallback = _followFallback.FollowPointFallback;
        state.FollowWarpDestination = _followFallback.FollowWarpDestination;
        state.FollowWarpConnector = _followFallback.FollowWarpConnector;
        state.FollowWarpSecond = _followFallback.FollowWarpSecond;
        state.FollowRange = _followFallback.FollowRange;
        state.FollowPersistentRange = _followFallback.FollowPersistentRange;
        state.FollowTargetSubscribed = _followFallback.FollowTargetSubscribed;
        return state;
    }
    internal COrderTarget _followCommand { get => (ExistingFollowState ?? _followFallback).FollowCommand; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowCommand = value; else _followFallback.FollowCommand = value; } }
    internal UnitLegacy _followTarget { get => (ExistingFollowState ?? _followFallback).FollowTarget; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowTarget = value; else _followFallback.FollowTarget = value; } }
    internal MovementExecution _followMovement { get => (ExistingFollowState ?? _followFallback).FollowMovement; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowMovement = value; else _followFallback.FollowMovement = value; } }
    internal CPathingFootprint _followFootprint { get => (ExistingFollowState ?? _followFallback).FollowFootprint; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowFootprint = value; else _followFallback.FollowFootprint = value; } }
    internal bool _followKeepsTarget { get => (ExistingFollowState ?? _followFallback).FollowKeepsTarget; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowKeepsTarget = value; else _followFallback.FollowKeepsTarget = value; } }
    internal bool _followMobileTarget { get => (ExistingFollowState ?? _followFallback).FollowMobileTarget; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowMobileTarget = value; else _followFallback.FollowMobileTarget = value; } }
    internal bool _followAtRange { get => (ExistingFollowState ?? _followFallback).FollowAtRange; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowAtRange = value; else _followFallback.FollowAtRange = value; } }
    internal bool _followPointFallback { get => (ExistingFollowState ?? _followFallback).FollowPointFallback; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowPointFallback = value; else _followFallback.FollowPointFallback = value; } }
    internal Vec2? _followWarpDestination { get => (ExistingFollowState ?? _followFallback).FollowWarpDestination; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpDestination = value; else _followFallback.FollowWarpDestination = value; } }
    internal Vec2 _followWarpConnector { get => (ExistingFollowState ?? _followFallback).FollowWarpConnector; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpConnector = value; else _followFallback.FollowWarpConnector = value; } }
    internal bool _followWarpSecond { get => (ExistingFollowState ?? _followFallback).FollowWarpSecond; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpSecond = value; else _followFallback.FollowWarpSecond = value; } }
    internal float _followRange { get => (ExistingFollowState ?? _followFallback).FollowRange; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowRange = value; else _followFallback.FollowRange = value; } }
    internal float _followPersistentRange { get => (ExistingFollowState ?? _followFallback).FollowPersistentRange; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowPersistentRange = value; else _followFallback.FollowPersistentRange = value; } }
    internal bool _followTargetSubscribed { get => (ExistingFollowState ?? _followFallback).FollowTargetSubscribed; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowTargetSubscribed = value; else _followFallback.FollowTargetSubscribed = value; } }


    // Typed native flags/error distinctions remain a host projection; the
    // mask=4 visibility contract now follows 6526a0/1bfd10/67c3f0.






}
