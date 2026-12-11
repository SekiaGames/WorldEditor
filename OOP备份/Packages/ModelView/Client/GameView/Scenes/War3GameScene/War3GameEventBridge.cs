
namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    internal void HandleSimEvent(ET.War3GameEventInfo info)
    {
        switch ((ET.War3GameEventKind)info.Kind)
        {
            case ET.War3GameEventKind.UnitDied:
            {
                Unit unit = PresentationById(info.UnitId);
                if (unit != null) OnSimUnitDied(unit);
                break;
            }
            case ET.War3GameEventKind.HeroLevel:
            {
                Unit unit = PresentationById(info.UnitId);
                if (unit == null) break;
                if (unit.Player == State.Sim.ViewPlayer) RefreshHud();
                if (ReferenceEquals(unit, PrimarySelection())) UpdateCommandCard();
                break;
            }
            case ET.War3GameEventKind.ConstructFinish:
            {
                Unit site = PresentationById(info.UnitId);
                if (site == null) break;
                site.View?.Play("Stand");
                OnConstructionFinished(site);
                Log.Info($"[SIM] built {site.Type?.Id} P{site.Player}");
                RefreshHud();
                UpdateCommandCard();
                break;
            }
            case ET.War3GameEventKind.DestructableDied:
                OnDestructableDied(info.TargetCreatureId);
                break;
            case ET.War3GameEventKind.TreeChopped:
            {
                Unit worker = PresentationById(info.UnitId);
                if (worker == null) break;
                worker.View?.PlayAttack(1f);
                OnTreeChopped(worker);
                break;
            }
            case ET.War3GameEventKind.SpellCast:
                OnServerSpellCast(info);
                break;
            case ET.War3GameEventKind.SpellEffect:
                OnServerSpellEffect(info);
                break;
            case ET.War3GameEventKind.UnitDamaged:
                OnServerUnitDamaged(info);
                break;
            case ET.War3GameEventKind.UnitAttacked:
                OnServerUnitAttacked(info);
                break;
            case ET.War3GameEventKind.UnitRevived:
                OnServerUnitRevived(info);
                break;
            case ET.War3GameEventKind.TrainFinish:
            {
                int trainedId = (int)info.UnitId;
                OnEtTrained(trainedId, PresentationById(info.SourceId));
                Unit view = PresentationById(info.UnitId);
                if (view != null) NotifyTrainedPresentation(trainedId, view);
                break;
            }
        }
    }

    private Unit PresentationById(long id) => PresentationBySimulationId(id);

    private Unit PresentationBySimulationId(long id)
    {
        foreach (Unit unit in State.Sim.AllUnits)
            if (unit != null && unit.SimulationId == id) return unit;
        return null;
    }
}
