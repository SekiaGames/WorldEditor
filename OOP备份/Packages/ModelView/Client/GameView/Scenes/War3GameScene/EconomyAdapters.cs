

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    TreeState FindDestructable(int id)
    {
        foreach (TreeState tree in State.Sim.Trees)
            if (tree != null && tree.CreationNumber == id) return tree;
        return default;
    }
}
