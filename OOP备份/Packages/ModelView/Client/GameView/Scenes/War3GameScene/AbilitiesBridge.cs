


namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{

    private static void SyncSimAutoCastFlag(Unit unit)
    {
        unit.AutoCast = unit.EtVitals.Entity != null && unit.EtVitals.Entity.AutoCastActive;
    }
}
