namespace ET.OpenWC3;



public sealed partial class World
{

    internal void DispatchOrderTargetHidden(UnitLegacy source)
    {
        if (SceneRef.Entity is { } scene)
            ET.EventSystem.Instance.Publish(scene, new War3OrderTargetHidden { Unit = source });
    }

    internal void DispatchOrderTargetTerminated(UnitLegacy source)
    {
        if (SceneRef.Entity is { } scene)
            ET.EventSystem.Instance.Publish(scene, new War3OrderTargetTerminated { Unit = source });
    }

    internal void DispatchOrderTargetOwnerChanged(UnitLegacy source)
    {
        if (SceneRef.Entity is { } scene)
            ET.EventSystem.Instance.Publish(scene, new War3OrderTargetOwnerChanged { Unit = source });
    }
}
