using System;

namespace ET.OpenWC3;



public sealed partial class CAbilityAttack
{
    internal World _guardTimerWorld { get => AttackState.GuardTimerWorld; set => AttackState.GuardTimerWorld = value; }
    internal COrder _guardCommand { get => AttackState.GuardCommand; set => AttackState.GuardCommand = value; }
    internal bool _guardCallbackDelivered { get => AttackState.GuardCallbackDelivered; set => AttackState.GuardCallbackDelivered = value; }
    // Projection of the guard bits only; other native attack flags still live
    // in separate task adapters during migration.
    internal ref int _guardFlags20 => ref AttackState.GuardFlags20;

    internal bool TryArmRootReturn(UnitLegacy unit,COrder command) => CAbilityAttackSystem.TryArmRootReturn(this, unit, command);
    internal void ArmGuardReturn(COrder command) => CAbilityAttackSystem.ArmGuardReturn(this, command);
    internal void DeliverGuardTimer(uint word) => CAbilityAttackSystem.DeliverGuardTimer(this, word);
    internal bool OwnsGuardReturn(COrder command) => CAbilityAttackSystem.OwnsGuardReturn(this, command);
    internal bool GuardReturnDelivered(COrder command) => CAbilityAttackSystem.GuardReturnDelivered(this, command);
    internal void DetachGuardCommand(COrder command) => CAbilityAttackSystem.DetachGuardCommand(this, command);
    internal void RemoveGuardTimer() => CAbilityAttackSystem.RemoveGuardTimer(this);
}
