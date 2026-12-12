using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


[EnableClass]
public sealed partial class JassGameNatives
{
    internal readonly List<Ability> ActiveItemCasts = new();

    internal float ClockScale
    {
        get => World == null ? 1f : JassTimerEventSystem.TimerState(this).ClockScale;
        set { if (World != null) JassTimerEventSystem.TimerState(this).ClockScale = value; }
    }

    internal EntityRef<TimerRef> ExpiredTimer
    {
        get => World == null ? default : JassTimerEventSystem.TimerState(this).ExpiredTimer;
        set { if (World != null) JassTimerEventSystem.TimerState(this).ExpiredTimer = value; }
    }



    public int LocalPlayerId => JassPlayerSetupSystem.LocalPlayerId(this);

    public int TrackedInventoryOwners => War3ItemOps.InventoryOwnerCount(World);

    public bool TrySpendResources(int playerId, int gold, int lumber)
    {
        if (!CanSpendResources(playerId, gold, lumber, out _)) return false;
        this.AddResources(playerId, -gold, -lumber);
        return true;
    }

    internal bool CanSpendResources(int playerId, int gold, int lumber, out string error)
    {
        error = null;
        PlayerState current = Player(playerId);
        if (current.Gold < gold)
        {
            error = "金币不足。";
            return false;
        }
        if (current.Lumber < lumber)
        {
            error = "木材不足。";
            return false;
        }
        return true;
    }

    public void RefundResources(int playerId, int gold, int lumber)
    {
        this.AddResources(playerId, gold, lumber);
    }
}
