using System;
namespace ET.OpenWC3.Pathing;

// UnitLegacy-owned CAbilityMove state. The task/path execution adapter lives in
// MovementExecution; it is not an ability and is never stored in this slot.
// The remaining CPower/CAbilityInterfaced base adapters are not yet unified.

public sealed partial class CAbilityMove : Ability
{
    internal void ApplyOnRemove()
    {
        if (_followCommand != null) EndFollow(_followCommand, interrupted: true);
                if (_holdCommand != null) EndHold(_holdCommand, interrupted: true);
                if (_moveCommand != null) EndMove(_moveCommand, interrupted: true);
                if (_patrolCommand != null) EndPatrol(_patrolCommand, interrupted: true);
                if (_patrolRequest != null) EndPatrol(_patrolRequest, interrupted: true);
                if (_pointAttack != null) EndPointAttack(_pointAttack.Command, interrupted: true);
    }


    internal bool MovementDisabled
    {
        get => MoveAbilityStateSystem.MovementDisabled(this);
        set => MoveAbilityStateSystem.SetMovementDisabled(this, value);
    }
 // Built-in command provider, not a castable spell.
    public uint Flags20 { get => MoveState.Flags20; set => MoveState.Flags20 = value; }

    public bool IsHolding => (Flags20 & 0x200) != 0;
    internal COrder _holdCommand { get => MoveState.HoldCommand; set => MoveState.HoldCommand = value; }
    internal COrderTarget _holdAttack { get => MoveState.HoldAttack; set => MoveState.HoldAttack = value; }
    internal COrderPoint _moveCommand { get => MoveState.MoveCommand; set => MoveState.MoveCommand = value; }
    internal MovementExecution _movement { get => MoveState.Movement; set => MoveState.Movement = value; }
    internal int _moveProgressTick { get => MoveState.MoveProgressTick; set => MoveState.MoveProgressTick = value; }
    internal float _moveMinDistance { get => MoveState.MoveMinDistance; set => MoveState.MoveMinDistance = value; }
    internal Vec2 _moveProgressPosition { get => MoveState.MoveProgressPosition; set => MoveState.MoveProgressPosition = value; }
    internal COrderPoint _patrolCommand { get => MoveState.PatrolCommand; set => MoveState.PatrolCommand = value; }
    internal COrderTarget _patrolLeg { get => MoveState.PatrolLeg; set => MoveState.PatrolLeg = value; }
    internal COrderPoint _patrolRequest { get => MoveState.PatrolRequest; set => MoveState.PatrolRequest = value; }
    internal COrderPoint _initialPatrolCycle { get => MoveState.InitialPatrolCycle; set => MoveState.InitialPatrolCycle = value; }
    internal bool _patrolDeferred { get => MoveState.PatrolDeferred; set => MoveState.PatrolDeferred = value; }
    internal Func<bool> _availabilityQuery { get => MoveState.AvailabilityQuery; set => MoveState.AvailabilityQuery = value; }
    internal System.Runtime.CompilerServices.ConditionalWeakTable<COrderTarget, PointAttackExecution> _pointExecutions => MoveState.PointExecutions;
    internal PointAttackExecution _pointAttack { get => MoveState.PointAttack; set => MoveState.PointAttack = value; }

    // Projection of installed simulation state. Native +268 also consults
    // object/tech/cheat services whose full lifecycle is still being migrated.


    internal bool RecoverFailedAttackPath(UnitLegacy previous) => CAbilityMoveSystem.RecoverFailedAttackPath(this, previous);
    internal int OrderEntryError(COrder command) => CAbilityMoveSystem.OrderEntryError(this, command);
    internal int OrderEntryError(int order, bool point = false) => CAbilityMoveSystem.OrderEntryError(this, order, point);
    internal void BeginInitialPatrol(COrderPoint request) => CAbilityMoveSystem.BeginInitialPatrol(this, request);
    internal COrder ExecuteInitialPatrol(COrderPoint request) => CAbilityMoveSystem.ExecuteInitialPatrol(this, request);

    public MovementExecution ActiveMoverFor(COrder command) =>
        ReferenceEquals(command,_followCommand) ? _followMovement
        : command is COrderTarget attackPoint && attackPoint.IsPointAttackCommand() ? PointAttackMover(attackPoint)
        : ReferenceEquals(command?.AsPointOrder(), _moveCommand) ? _movement
        : ReferenceEquals(command?.AsPointOrder(), _patrolCommand) ? _patrolLeg?.ActiveMover() ?? default : default;


























    internal void BeginPatrol(COrderPoint command) => CAbilityMoveSystem.BeginPatrol(this, command);
    internal COrder ExecutePatrol(COrderPoint command, float dt) => CAbilityMoveSystem.ExecutePatrol(this, command, dt);
    internal void EndPatrol(COrder command, bool interrupted) => CAbilityMoveSystem.EndPatrol(this, command, interrupted);
    internal void BeginMove(COrderPoint command) => CAbilityMoveSystem.BeginMove(this, command);
    internal COrder ExecuteMove(COrderPoint command, float dt) => CAbilityMoveSystem.ExecuteMove(this, command, dt);
    internal void EndMove(COrder command, bool interrupted) => CAbilityMoveSystem.EndMove(this, command, interrupted);
    internal void BeginHold(COrder command) => CAbilityMoveSystem.BeginHold(this, command);
    internal COrder ExecuteHold(COrder command, float dt) => CAbilityMoveSystem.ExecuteHold(this, command, dt);
    internal void EndAttack(bool interrupted) => CAbilityMoveSystem.EndAttack(this, interrupted);
    internal void EndHold(COrder command, bool interrupted) => CAbilityMoveSystem.EndHold(this, command, interrupted);

}
