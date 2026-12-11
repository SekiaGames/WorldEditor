using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    EntityRef<TimerRef> _expiredTimer;

    public int ActiveTimerCount
    {
        get
        {
            int count = 0;
            foreach (TimerRef timer in War3TimerOps.All(World))
                if (timer?.Running == true) count++;
            return count;
        }
    }

    public TimerRef CreateTimer() => War3TimerOps.Create(World);

    public void DestroyTimer(TimerRef timer)
    {
        if (timer == null) return;
        timer.Running = false;
        timer.Removed = true;
        War3TimerOps.Destroy(World, timer);
    }

    public void TimerStart(TimerRef timer, float timeout, bool periodic,
        Action<TimerRef> callback = null)
    {
        if (timer == null) return;
        timer.Timeout = timer.Remaining = timeout;
        timer.Periodic = periodic;
        timer.Elapsed = 0f;
        timer.Running = true;
        War3TimerOps.SetCallback(World, timer, callback);
    }

    public void PauseTimer(TimerRef timer)
    {
        if (timer != null) timer.Running = false;
    }

    public void ResumeTimer(TimerRef timer)
    {
        if (timer != null) timer.Running = true;
    }

    public float TimerGetElapsed(TimerRef timer) => timer?.Elapsed ?? 0f;

    public float TimerGetRemaining(TimerRef timer) => timer?.Remaining ?? 0f;

    public float TimerGetTimeout(TimerRef timer) => timer?.Timeout ?? 0f;

    public TimerRef GetExpiredTimer() => _expiredTimer.Entity;

    void AdvanceTimers(float delta)
    {
        foreach (TimerRef timer in War3TimerOps.All(World))
        {
            if (timer == null || timer.Removed || !timer.Running) continue;
            timer.Elapsed += delta;
            timer.Remaining -= delta;
            if (timer.Remaining > 0f) continue;
            if (timer.Periodic)
            {
                timer.Remaining += Math.Max(0.0001f, timer.Timeout);
                if (timer.Remaining <= 0f) timer.Remaining = timer.Timeout;
            }
            else timer.Running = false;
            timer.Firings++;
            EntityRef<TimerRef> previous = _expiredTimer;
            _expiredTimer = timer;
            try { (War3TimerOps.GetCallback(World, timer) as Action<TimerRef>)?.Invoke(timer); }
            finally { _expiredTimer = previous; }
        }
    }

    public double GameStateValue(int stateId) => stateId switch
    {
        (int)War3GameStateId.DivineIntervention => 0,
        (int)War3GameStateId.Disconnected => 0,
        (int)War3GameStateId.TimeOfDay => World?.TimeOfDay ?? 0,
        _ => 0,
    };

    public static bool CompareLimit(double value, int operation, double limit) => operation switch
    {
        (int)War3LimitOp.LessThan => value < limit,
        (int)War3LimitOp.LessThanOrEqual => value <= limit,
        (int)War3LimitOp.Equal => Math.Abs(value - limit) < 0.000001,
        (int)War3LimitOp.GreaterThanOrEqual => value >= limit,
        (int)War3LimitOp.GreaterThan => value > limit,
        (int)War3LimitOp.NotEqual => Math.Abs(value - limit) >= 0.000001,
        _ => false,
    };

    public static bool CompareVariableLimit(double value, int operation, double limit) =>
        operation switch
        {
            (int)War3LimitOp.LessThan => value < limit,
            (int)War3LimitOp.LessThanOrEqual => value <= limit,
            (int)War3LimitOp.Equal => value == limit,
            (int)War3LimitOp.GreaterThanOrEqual => value >= limit,
            (int)War3LimitOp.GreaterThan => value > limit,
            (int)War3LimitOp.NotEqual => value != limit,
            _ => false,
        };

    public bool DispatchGameEvent(War3EventId eventId)
    {
        int id = (int)eventId;
        if (!War3EventCatalog.HasScope(id, War3EventScope.Game)
            || !War3EventCatalog.TryMap(id, out GameEvent gameEvent)) return false;
        EventBus.Fire(World, new EventContext { Event = gameEvent, JassEventId = id });
        return true;
    }

    public bool DispatchPlayerEvent(int playerId, War3EventId eventId)
    {
        int id = (int)eventId;
        if (!War3EventCatalog.HasScope(id, War3EventScope.Player)
            || !War3EventCatalog.TryMap(id, out GameEvent gameEvent)) return false;
        EventBus.Fire(World, new EventContext
        {
            Event = gameEvent,
            TriggerPlayerId = playerId,
            JassEventId = id,
        });
        return true;
    }

    public bool DispatchUnitSummoned(UnitLegacy summoningUnit, UnitLegacy summonedUnit)
    {
        if (summoningUnit == null || summonedUnit == null) return false;
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.UnitSummoned,
            Source = summoningUnit,
            Target = summonedUnit,
            TriggerUnit = summoningUnit,
            SummoningUnit = summoningUnit,
            SummonedUnit = summonedUnit,
        });
        return true;
    }

    public void DispatchPlayerChat(int playerId, string message)
    {
        string text = message ?? "";
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.PlayerChat,
            TriggerPlayerId = playerId,
            ChatString = text,
            JassEventId = (int)War3EventId.PlayerChat,
        });
    }

    public void FirePlayerStateEvents(int playerId, int stateId)
    {
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.PlayerStateChanged,
            TriggerPlayerId = playerId,
            PlayerStateId = stateId,
            JassEventId = (int)War3EventId.PlayerStateLimit,
        });
    }
}