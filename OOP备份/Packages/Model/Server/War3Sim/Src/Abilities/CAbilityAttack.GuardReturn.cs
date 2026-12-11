using System;
using ET.StandalonePathing.Combat;
using NativeAttack=ET.StandalonePathing.Abilities.CAbilityAttack;

namespace ET.OpenWC3;



public sealed partial class CAbilityAttack
{
    internal NativeAttackTimers _guardTimers;
    internal World _guardTimerWorld;
    internal COrder _guardCommand;
    internal bool _guardCallbackDelivered;
    // Projection of the guard bits only; other native attack flags still live
    // in separate task adapters during migration.
    internal int _guardFlags20;

    internal bool TryArmRootReturn(UnitLegacy unit,COrder command) => CAbilityAttackSystem.TryArmRootReturn(this, unit, command);
    internal void ArmGuardReturn(COrder command) => CAbilityAttackSystem.ArmGuardReturn(this, command);
    internal void DeliverGuardTimer(uint word) => CAbilityAttackSystem.DeliverGuardTimer(this, word);
    internal bool OwnsGuardReturn(COrder command) => CAbilityAttackSystem.OwnsGuardReturn(this, command);
    internal bool GuardReturnDelivered(COrder command) => CAbilityAttackSystem.GuardReturnDelivered(this, command);
    internal void DetachGuardCommand(COrder command) => CAbilityAttackSystem.DetachGuardCommand(this, command);
    internal void RemoveGuardTimer() => CAbilityAttackSystem.RemoveGuardTimer(this);
}
