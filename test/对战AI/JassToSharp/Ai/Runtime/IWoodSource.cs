using OpenWC3;

namespace OpenWC3.JassToSharp.Ai.Runtime;

public interface IWoodSource
{
    bool TryNearestTree(Vec2 from, out int treeId, out Vec2 position);

    Vec2 PositionOf(int treeId);

    bool IsAlive(int treeId);

    float RadiusOf(int treeId);

    int Chop(int treeId, int amount);
}
