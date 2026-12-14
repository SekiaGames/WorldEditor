using System;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;

public sealed partial class CAbilityAttack
{
    internal void ApplyOnRemove()
    {
        CAbilityAttackSystem.RemoveTargetOrder(this);
    }

    public bool HasPendingExecution => _targetExecution != null;
    internal TargetAttackExecution _targetExecution;

    public void RestartAcquisition(UnitLegacy unit) => CAbilityAttackSystem.RestartAcquisition(this, unit);
    public bool ExecuteAttack(UnitLegacy unit,float dt) => CAbilityAttackSystem.Execute(this, unit, dt);
    public void ResetAttack() => CAbilityAttackSystem.Reset(this);
    internal bool OwnsTargetOrder(COrder command) => CAbilityAttackSystem.OwnsTargetOrder(this, command);
    public MovementExecution ChaseFor(COrder command) => CAbilityAttackSystem.ChaseFor(this, command);

    internal void BeginTargetOrder(COrderTarget command) => CAbilityAttackSystem.BeginTargetOrder(this, command);
    internal COrder ExecuteTargetOrder(COrderTarget command, float dt) => CAbilityAttackSystem.ExecuteTargetOrder(this, command, dt);
    internal bool RetargetTargetOrder(COrderTarget command, UnitLegacy source) => CAbilityAttackSystem.RetargetTargetOrder(this, command, source);
    internal void EndTargetOrder(COrderTarget command, bool interrupted) => CAbilityAttackSystem.EndTargetOrder(this, command, interrupted);

}
