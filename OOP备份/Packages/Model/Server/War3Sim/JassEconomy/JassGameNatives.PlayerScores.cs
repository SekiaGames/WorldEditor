using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly Dictionary<int, int> _goldLostToUpkeep = new();

    public int ReadPlayerScore(PlayerState player, int score)
    {
        if (player == null) return 0;
        int gold = player.States.GetValueOrDefault(15);
        int lost = _goldLostToUpkeep.GetValueOrDefault(player.Number);
        return score switch
        {
            10 => SaturatingAdd(gold, lost),
            11 => gold,
            12 => lost,
            16 => player.States.GetValueOrDefault(16),
            _ => 0,
        };
    }

    internal void RecordHarvestScore(int playerId, bool gold, int gross, int credited)
    {
        PlayerState player = Player(playerId);
        int state = gold ? 15 : 16;
        player.States[state] = SaturatingAdd(player.States.GetValueOrDefault(state), credited);
        if (gold)
            _goldLostToUpkeep[playerId] = SaturatingAdd(
                _goldLostToUpkeep.GetValueOrDefault(playerId), Math.Max(0, gross - credited));
        FirePlayerStateEvents(playerId, state);
    }

    static int SaturatingAdd(int value, int amount) =>
        (int)Math.Clamp((long)value + amount, int.MinValue, int.MaxValue);
}