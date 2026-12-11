using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public int GetPlayerStateValue(int playerId, int stateId) => stateId switch
    {
        1 => Player(playerId).Gold,
        2 => Player(playerId).Lumber,
        4 => CurrentFoodUsed(playerId),
        5 => CurrentFoodCap(playerId),
        _ => Player(playerId).States.GetValueOrDefault(stateId),
    };

    public void SetPlayerResources(int playerId, int gold, int lumber)
    {
        PlayerState player = Player(playerId);
        player.Gold = gold;
        player.Lumber = lumber;
    }

    public void SetPlayerAlliedVictory(int playerId, bool enabled)
        => Player(playerId).States[8] = enabled ? 1 : 0;

    public void AddResources(int playerId, int gold, int lumber)
    {
        PlayerState player = Player(playerId);
        player.Gold += gold;
        player.Lumber += lumber;
    }
}