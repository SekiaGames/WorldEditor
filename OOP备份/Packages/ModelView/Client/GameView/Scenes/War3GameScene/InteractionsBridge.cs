

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private bool TreeAlive(TreeState tree) => tree != null && !tree.Dead;

    private void OnDestructableDied(int creationNumber)
    {
        TreeState tree = FindDestructable(creationNumber);
        if (tree == null) return;
        RemoveSimTreePathing(tree);
        tree.PlayDeath();
    }

    private bool ReleaseSimCargo(Unit carrier, Unit passenger)
    {
        if (carrier == null || passenger == null || !CanControl(carrier)) return false;
        return SendUnitOrder(ET.War3OrderKind.UnloadCargo, carrier.Position, false, passenger,
            new[] { carrier });
    }
}
