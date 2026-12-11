using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly Dictionary<(int Player, int State), int> _observedPlayerFoodEvents = new();

    public event Action<int, int> PlayerFoodObserved;

    public void ObservePlayerFoodEvent(int playerId, int stateId)
    {
        if (stateId is not (4 or 5)) return;
        _observedPlayerFoodEvents[(playerId, stateId)] = ReadPlayerFoodState(playerId, stateId);
    }

    int ReadPlayerFoodState(int playerId, int stateId) => stateId switch
    {
        4 => CurrentFoodUsed(playerId),
        5 => CurrentFoodCap(playerId),
        _ => 0,
    };

    public void PollPlayerFoodEvents()
    {
        if (_observedPlayerFoodEvents.Count == 0) return;
        var keys = new List<(int Player, int State)>(_observedPlayerFoodEvents.Keys);
        foreach (var key in keys)
        {
            int current = ReadPlayerFoodState(key.Player, key.State);
            if (_observedPlayerFoodEvents.TryGetValue(key, out int previous)
                && previous == current) continue;
            _observedPlayerFoodEvents[key] = current;
            FirePlayerStateEvents(key.Player, key.State);
            PlayerFoodObserved?.Invoke(key.Player, key.State);
        }
    }
}