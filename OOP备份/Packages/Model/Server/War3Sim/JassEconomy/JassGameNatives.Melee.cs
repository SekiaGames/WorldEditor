using System.Collections.Generic;

namespace ET.OpenWC3.Game;

public sealed partial class JassGameNatives
{
    internal readonly HashSet<int> MeleeDefeatedPlayers = new();
    internal bool MeleeGameOver;
    internal bool MeleeVictoryDialogShown;
    internal bool MeleeDefeatDialogShown;

}
