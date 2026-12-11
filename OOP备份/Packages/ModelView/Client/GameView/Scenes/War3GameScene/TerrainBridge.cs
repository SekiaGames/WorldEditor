
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private readonly Dictionary<int, int> _simDoodadPathingHandles = new();

    private void RemoveSimTreePathing(TreeState tree)
    {
        if (tree == null) return;
        RemoveSimDoodadPathing(tree.CreationNumber);
    }

    private void RemoveSimDoodadPathing(int creationNumber)
    {
        if (!_simDoodadPathingHandles.Remove(creationNumber, out int handle)) return;
        State.Visual.World.Entity.ClientTerrain?.RemovePathingOverlay(handle);
    }


}
