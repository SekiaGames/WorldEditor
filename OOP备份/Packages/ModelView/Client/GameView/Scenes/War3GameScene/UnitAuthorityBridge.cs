using ET.Client;
using Godot;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{

    private ET.War3UnitWorldComponent EtUnitWorld
        => ClientScene.Entity?.GetComponent<ET.War3UnitWorldComponent>();

    internal void HandleEtUnitDespawned(ET.M2C_War3UnitDespawn message)
    {
        if (message?.RemovedIds == null) return;
        foreach (long id in message.RemovedIds)
        {
            Unit unit = PresentationById(id);
            if (unit != null) RemoveSimPresentation(unit);
        }
    }

    internal void HandleEtUnitSpawned(int id)
    {
        Unit view = PresentationById(id);
        if (view == null)
        {
            ET.Unit mirror = EtUnitWorld?.ClientUnit(id);
            if (mirror == null) return;
            ET.War3UnitIdentityComponent identity = mirror.GetComponent<ET.War3UnitIdentityComponent>();
            if (identity == null || string.IsNullOrEmpty(identity.TypeId)) return;
            view = Spawn(identity.TypeId, identity.Team, mirror.Position.x, mirror.Position.z,
                YawOf(mirror.Rotation), 0f, 1f);
            if (view == null) return;
            view.EtSimulationId = id;
            ApplyInitialIdle(view);
        }
        BindEtMirror(view, id);
        NotifyTrainedPresentation(id, view);
        if (State.UI.Selected.Contains(view)) OnSelectionChanged();
    }

    private static float YawOf(Unity.Mathematics.quaternion rotation)
    {
        float x = rotation.value.x, y = rotation.value.y, z = rotation.value.z, w = rotation.value.w;
        return Mathf.Atan2(2f * (x * z + w * y), 1f - 2f * (x * x + y * y));
    }

    private void BindEtMirror(Unit unit, int id)
    {
        unit.EtVitals = EtUnitWorld?.ClientUnit(id)
            ?.GetComponent<ET.War3UnitVitalsComponent>();
        unit.EtBuffs = EtUnitWorld?.ClientUnit(id)
            ?.GetComponent<ET.War3UnitBuffComponent>();
        unit.EtAbilities = EtUnitWorld?.ClientUnit(id)
            ?.GetComponent<ET.Client.War3UnitAbilityListComponent>();
        unit.EtVisualEffects = EtUnitWorld?.ClientUnit(id)
            ?.GetComponent<ET.Client.War3UnitVisualEffectComponent>();
    }
}
