using System.Linq;
using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public readonly struct MeleeStatus
    {
        public readonly IReadOnlyList<int> Defeated;
        public readonly IReadOnlyList<int> Alive;
        public readonly bool Finished;

        public MeleeStatus(IReadOnlyList<int> Defeated, IReadOnlyList<int> Alive, bool Finished)
        {
            this.Defeated = Defeated;
            this.Alive = Alive;
            this.Finished = Finished;
        }
    }

    readonly HashSet<int> _meleeDefeatedPlayers = new();
    bool _meleeGameOver;
    bool _meleeVictoryDialogShown;
    bool _meleeDefeatDialogShown;

    // Blizzard.j MeleeInitVictoryDefeat → MeleeCheckForLosersAndVictors：
    // 本地玩家按 GLOBALSTRINGS 的 GAMEOVER_* 文本收对话框，不另造结算面板。
    public MeleeStatus CheckMeleeResults(IReadOnlyCollection<int> activePlayers)
    {
        MeleeStatus status = EvaluateMelee(activePlayers);
        foreach (int id in status.Alive) _meleeDefeatedPlayers.Remove(id);
        if (_meleeGameOver) return status;

        foreach (int id in status.Defeated) _meleeDefeatedPlayers.Add(id);
        if (status.Finished) _meleeGameOver = true;

        bool localDefeated = _meleeDefeatedPlayers.Contains(_localPlayerId);
        if (localDefeated)
        {
            if (!_meleeDefeatDialogShown) ShowMeleeDefeatDialog();
            return status;
        }
        if (_meleeGameOver && !_meleeVictoryDialogShown && status.Alive.Count > 0
            && (status.Alive.Contains(_localPlayerId)
                || PlayerAllied(_localPlayerId, status.Alive[0])))
            ShowMeleeVictoryDialog();
        return status;
    }

    void ShowMeleeVictoryDialog()
    {
        _meleeVictoryDialogShown = true;
        War3Dialog dialog = CreateDialog();
        DialogSetMessage(dialog, "胜利！");
        DialogAddButton(dialog, "继续游戏", 'C');
        DialogAddQuitButton(dialog, true, "退出游戏", 'Q');
        DialogDisplay(_localPlayerId, dialog, true);
    }

    void ShowMeleeDefeatDialog()
    {
        _meleeDefeatDialogShown = true;
        War3Dialog dialog = CreateDialog();
        DialogSetMessage(dialog, "你没能达到胜利。");
        DialogAddQuitButton(dialog, true, "退出游戏", 'Q');
        DialogDisplay(_localPlayerId, dialog, true);
    }

    public MeleeStatus EvaluateMelee(IReadOnlyCollection<int> activePlayers)
    {
        var defeated = new List<int>();
        var alive = new List<int>();
        var active = activePlayers ?? Array.Empty<int>();
        var activeSet = new HashSet<int>(active);
        foreach (int id in active)
        {
            // MeleeGetAllyStructureCount: 盟友建筑也算活着，避免 2v2 丢自家基地就判负。
            bool hasBuilding = false;
            foreach (UnitLegacy unit in World.Units)
            {
                if (unit == null || unit.Removed || !unit.Alive || !activeSet.Contains(unit.PlayerId))
                    continue;
                if (!UnitIsBuilding(unit.TypeId)) continue;
                if (unit.PlayerId != id && !PlayerAllied(id, unit.PlayerId)) continue;
                hasBuilding = true;
                break;
            }
            if (hasBuilding) alive.Add(id);
            else defeated.Add(id);
        }
        bool finished = alive.Count > 0 && active.Count >= 2;
        if (finished)
        {
            // MeleePlayerIsOpponent: 双方外交同盟且都开“联盟胜利”才不算对手。
            for (int left = 0; left < alive.Count && finished; left++)
            {
                for (int right = 0; right < alive.Count; right++)
                {
                    if (left == right) continue;
                    if (!IsMeleeOpponent(alive[left], alive[right])) continue;
                    finished = false;
                    break;
                }
            }
        }
        return new MeleeStatus(defeated, alive, finished);
    }

    bool IsMeleeOpponent(int playerId, int otherPlayerId)
    {
        if (playerId == otherPlayerId) return false;
        if (!PlayerAllied(playerId, otherPlayerId) || !PlayerAllied(otherPlayerId, playerId))
            return true;
        return GetPlayerStateValue(playerId, 8) != 1
            || GetPlayerStateValue(otherPlayerId, 8) != 1;
    }
}