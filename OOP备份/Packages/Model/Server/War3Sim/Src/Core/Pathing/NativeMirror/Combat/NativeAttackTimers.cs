namespace ET.StandalonePathing.Combat;

using System;
using ET.OpenWC3;
using Execution;

public sealed record NativeAttackTimers
{
    private readonly NativeRelationClock _clock;
    private readonly ET.OpenWC3.CAbilityAttack _owner;

    public NativeAttackTimers(NativeRelationClock clock, ET.OpenWC3.CAbilityAttack owner)
    {
        _clock = clock;
        _owner = owner;
    }

    private ET.OpenWC3.UnitAttackTimerSlot Slot(int offset)
    {
        ET.OpenWC3.Unit unit = _owner.Owner.EcsUnit;
        ET.OpenWC3.UnitAttackTimerSlots slots = unit.GetComponent<ET.OpenWC3.UnitAttackTimerSlots>()
            ?? unit.AddComponent<ET.OpenWC3.UnitAttackTimerSlots>();
        foreach (ET.Entity child in slots.Children.Values)
            if (child is ET.OpenWC3.UnitAttackTimerSlot existing && existing.Offset == offset)
                return existing;
        ET.OpenWC3.UnitAttackTimerSlot created = slots.AddChild<ET.OpenWC3.UnitAttackTimerSlot, int>(offset);
        created.Clock = _clock;
        return created;
    }

    public float Remaining(int offset) => UnitAttackTimerSlotOps.Remaining(Slot(offset));

    public void Cancel(int offset) => UnitAttackTimerSlotOps.Cancel(Slot(offset));

    private void Schedule(int offset, uint word, float delay)
    {
        ET.OpenWC3.UnitAttackTimerSlot slot = Slot(offset);
        slot.Word = word;
        UnitAttackTimerSlotOps.Schedule(slot, delay, false, () => _owner.DeliverGuardTimer(word));
    }

    public void ScheduleReaction(float delay) => Schedule(0x1c4, 0xd01af, delay);

    public void ArmGuardReturn(ref int flags, Func<float> readGuardReturnTime)
        => NativeGuardReturnControl.Arm(ref flags, () => Cancel(0x280),
            readGuardReturnTime, (delay, word) => Schedule(0x280, word, delay));

    public void CancelGuardReturn(ref int flags)
        => NativeGuardReturnControl.Cancel(ref flags, () => Cancel(0x280));

    public void RefreshGuardReturn(ref int flags, int player, bool ownerBit4)
        => NativeGuardReturnControl.Refresh(ref flags, player, ownerBit4,
            () => Cancel(0x280));

    public void ScheduleAttack(float delay, bool rearm, int slot,
        Action prepare47e510, Func<int, float> weaponTiming168)
        => NativeAttackSchedule.Run(delay, rearm, slot, prepare47e510,
            () => Remaining(0x1d8), () => Cancel(0x1d8),
            value => Schedule(0x1d8, 0xd01b0, value), weaponTiming168,
            value => Schedule(0x1ec, 0xd01b1, value));

    public void ScheduleRecovery(int slot, Func<int, float> weaponTiming18c)
        => NativeAttackRecoverySchedule.Run(slot, weaponTiming18c,
            () => Remaining(0x1d8), value => Schedule(0x1d8, 0xd01b0, value),
            value => Schedule(0x200, 0xd01b2, value));
}
