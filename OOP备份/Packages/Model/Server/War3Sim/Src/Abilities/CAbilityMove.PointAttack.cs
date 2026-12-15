﻿using System.Runtime.CompilerServices;

namespace ET.OpenWC3.Pathing;


[EnableClass]
public sealed partial class CAbilityMove
{
    internal PointAttackExecution _pointAttack;
    internal readonly ConditionalWeakTable<COrderTarget,PointAttackExecution> _pointExecutions=new();
    internal PointAttackExecution PointState(COrderTarget command)=>
        command!=null&&_pointExecutions.TryGetValue(command,out var state)?state:null;
    internal bool OwnsPointAttack(COrderTarget command)=>ReferenceEquals(_pointAttack?.Command,command)&&_pointAttack!=null;
    public MovementExecution PointAttackMover(COrderTarget command)=>OwnsPointAttack(command)?_pointAttack.ActiveMover:default;
    public MovementExecution PointAttackTerminal(COrderTarget command)=>PointState(command)?.DiagnosticTerminalMover ?? default;
    public MovementExecution PointAttackTravel(COrderTarget command)=>PointState(command)?.DiagnosticTravelMover ?? default;
    public AttackMoveCursorSource PointAttackCursor(COrderTarget command)=>
        OwnsPointAttack(command)?_pointAttack.DiagnosticCursorSource:AttackMoveCursorSource.Terminal;
    public UnitLegacy PointEngagedTarget(COrderTarget command)=>OwnsPointAttack(command)?_pointAttack.EngagedTarget:null;
    public Vec2 PointStrategicPoint(COrderTarget command)=>OwnsPointAttack(command)?_pointAttack.StrategicPoint:command.RequestMoveTarget();
    public UnitLegacy PointStrategicTarget(COrderTarget command)=>OwnsPointAttack(command)?_pointAttack.StrategicTarget:command.RequestStrategicTarget();
    public bool PointIsMovingWith(COrderTarget command,MovementGroup group)=>OwnsPointAttack(command)&&_pointAttack.IsMovingWith(group);
    public bool PointIsEngagedWith(COrderTarget command,UnitLegacy target)=>OwnsPointAttack(command)&&_pointAttack.IsEngagedWith(target);
    public bool RetargetPointObjective(COrderTarget command,UnitLegacy target)
    {
        if(!OwnsPointAttack(command))return false;
        _pointAttack.RetargetCaptainObjective(target);return true;
    }

    internal void BeginPointAttack(COrderTarget command) => CAbilityMoveSystem.BeginPointAttack(this, command);
    internal COrder ExecutePointAttack(COrderTarget command, float dt) => CAbilityMoveSystem.ExecutePointAttack(this, command, dt);
    public bool RetargetPointFromDamage(COrderTarget command, UnitLegacy source) => CAbilityMoveSystem.RetargetPointFromDamage(this, command, source);
    public void EndPointAttack(COrderTarget command, bool interrupted) => CAbilityMoveSystem.EndPointAttack(this, command, interrupted);




    // Existing march/acquisition adapter, now unit-owned. Native tasks and the
    // old strategic/group policy still need their complete protocol migration.
}
