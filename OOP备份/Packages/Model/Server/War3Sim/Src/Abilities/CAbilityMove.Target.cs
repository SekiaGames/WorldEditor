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

    UnitAbilityFollowState ExistingFollowState => Owner == null ? null : Owner.EcsUnit?.GetComponent<UnitAbilityFollowState>();
    UnitAbilityFollowState EnsureFollowState()
    {
        UnitAbilityFollowState state = ExistingFollowState;
        if (state != null) return state;
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        if (unit == null) return null;
        state = unit.AddComponent<UnitAbilityFollowState>();
        return state;
    }
    internal COrderTarget _followCommand { get => (ExistingFollowState?.FollowCommand ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowCommand = value; } }
    internal UnitLegacy _followTarget { get => (ExistingFollowState?.FollowTarget ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowTarget = value; } }
    internal MovementExecution _followMovement { get => (ExistingFollowState?.FollowMovement ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowMovement = value; } }
    internal CPathingFootprint _followFootprint { get => (ExistingFollowState?.FollowFootprint ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowFootprint = value; } }
    internal bool _followKeepsTarget { get => (ExistingFollowState?.FollowKeepsTarget ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowKeepsTarget = value; } }
    internal bool _followMobileTarget { get => (ExistingFollowState?.FollowMobileTarget ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowMobileTarget = value; } }
    internal bool _followAtRange { get => (ExistingFollowState?.FollowAtRange ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowAtRange = value; } }
    internal bool _followPointFallback { get => (ExistingFollowState?.FollowPointFallback ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowPointFallback = value; } }
    internal Vec2? _followWarpDestination { get => (ExistingFollowState?.FollowWarpDestination ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpDestination = value; } }
    internal Vec2 _followWarpConnector { get => (ExistingFollowState?.FollowWarpConnector ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpConnector = value; } }
    internal bool _followWarpSecond { get => (ExistingFollowState?.FollowWarpSecond ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpSecond = value; } }
    internal float _followRange { get => (ExistingFollowState?.FollowRange ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowRange = value; } }
    internal float _followPersistentRange { get => (ExistingFollowState?.FollowPersistentRange ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowPersistentRange = value; } }
    internal bool _followTargetSubscribed { get => (ExistingFollowState?.FollowTargetSubscribed ?? default); set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowTargetSubscribed = value; } }


    // Typed native flags/error distinctions remain a host projection; the
    // mask=4 visibility contract now follows 6526a0/1bfd10/67c3f0.






}
