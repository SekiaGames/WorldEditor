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

    internal readonly HashSet<int> MeleeDefeatedPlayers = new();
    internal bool MeleeGameOver;
    internal bool MeleeVictoryDialogShown;
    internal bool MeleeDefeatDialogShown;

}
