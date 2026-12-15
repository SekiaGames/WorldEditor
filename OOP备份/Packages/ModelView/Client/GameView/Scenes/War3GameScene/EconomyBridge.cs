using ET.WorldEditor.Game.Legacy;
using GameUiCommand = ET.OpenWC3.Game.GameUiCommand;
using GameUiCommandKind = ET.OpenWC3.Game.GameUiCommandKind;

using Godot;
using ET.Client;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    
    const int SimHarvestCapacity = 10;
    const float SimHarvestInterval = 1.1f;





    void ApplyHarvestPhase(Unit worker, ET.OpenWC3.Game.JassGameNatives.PlayerHarvestOrder.Phase phase, bool gold)
    {
        if (State.UI.Economy.Entity.HarvestPhase.TryGetValue(worker, out var last) && last.Phase == (int)phase && last.Gold == gold) return;
        State.UI.Economy.Entity.HarvestPhase[worker] = ((int)phase, gold);
        if (phase == ET.OpenWC3.Game.JassGameNatives.PlayerHarvestOrder.Phase.Harvesting) return;
        worker.View.Play(phase switch
        {
            ET.OpenWC3.Game.JassGameNatives.PlayerHarvestOrder.Phase.ToResource => "Walk",
            ET.OpenWC3.Game.JassGameNatives.PlayerHarvestOrder.Phase.ToHome => "Walk",
            _ => "Stand",
        });
    }

    void ApplyHarvestWork(Unit worker, ET.War3UnitVitalsComponent vitals)
    {
        string work = vitals.WorkAnimation;
        int workerId = worker.SimulationId;
        if (string.IsNullOrEmpty(work) || worker.View == null)
        {
            State.UI.Economy.Entity.HarvestWork.Remove(workerId);
            return;
        }
        string harvest = vitals.HarvestBundle ?? "";
        if (State.UI.Economy.Entity.HarvestWork.TryGetValue(workerId, out var last)
            && last.Version == vitals.HarvestRestart && last.Harvest == harvest) return;
        State.UI.Economy.Entity.HarvestWork[workerId] = (vitals.HarvestRestart, harvest);
        string animation = work;
        if (!string.IsNullOrEmpty(vitals.HarvestSecondary))
            animation = animation + " " + vitals.HarvestSecondary;
        worker.View.Play(animation, 1f, true, vitals.HarvestFollowup);
    }
    void ApplyPendingRally(int trainedId, Unit unit)
    {
        if (unit == null) return;
        if (!State.UI.Economy.Entity.PendingRally.Remove(trainedId, out (int MineId, TreeState Tree) rally)) return;
        Unit mine = rally.MineId > 0 ? PresentationById(rally.MineId) : null;
        if (mine != null)
            SendUnitOrder(ET.War3OrderKind.HarvestUnit, mine.Position, false, mine,
                new[] { unit });
        else if (rally.Tree != null)
            SendUnitOrder(ET.War3OrderKind.HarvestTree, rally.Tree.Position, false, null,
                new[] { unit }, rally.Tree.CreationNumber);
    }

    void TickSimEconomy(float delta)
    {
        TickSimTraining();
        TickSimRepair(delta);
        TickSimHarvest(delta);
    }





















    void TickSimRepair(float delta)
    {
        foreach (Unit worker in State.Sim.AllUnits)
        {
            if (worker == null || !worker.SimAlive || !worker.IsWorker) continue;
            ET.War3UnitVitalsComponent vitals = worker.EtVitals;
            worker.Repairing = vitals != null && vitals.RepairTargetId != 0;
        }
    }

    void TickSimTraining()
    {
        foreach (EntityRef<ET.Client.EconomyTrainJob> staleJob in State.UI.Economy.Entity.TrainJobs) staleJob.Entity?.Dispose();
        State.UI.Economy.Entity.TrainJobs.Clear();
        foreach (Unit building in State.Sim.AllUnits)
        {
            if (building == null || !building.SimAlive || !building.IsBuilding) continue;
            ET.War3UnitQueueComponent queue = EtUnitWorld?
                .ClientUnit(building.SimulationId)?.GetComponent<ET.War3UnitQueueComponent>();
            if (queue == null || queue.Items.Count == 0) continue;
            for (int index = 0; index < queue.Items.Count; index++)
            {
                ET.War3QueueStateInfo job = queue.Items[index];
                ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind kind =
                    (ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind)job.Kind;
                ET.Client.EconomyTrainJob trainJob = State.UI.Economy.Entity.AddChild<ET.Client.EconomyTrainJob>();
                trainJob.BuildingId = building.SimulationId;
                trainJob.Kind = kind switch
                {
                    ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Research => "research",
                    ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.BuildingUpgrade => "upgrade",
                    ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Revival => "revive",
                    _ => "train",
                };
                trainJob.Type = kind is ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Training
                    or ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Revival
                    ? ET.WorldEditor.Game.Legacy.UnitFactory.Get(job.Rawcode) : default;
                trainJob.Upgrade = kind == ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Research
                    ? TechTree.Upgrade(job.Rawcode) : default;
                trainJob.TargetId = kind == ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.BuildingUpgrade
                    ? job.Rawcode : null;
                trainJob.Level = job.Level;
                trainJob.Total = job.Total;
                trainJob.Remaining = job.Remaining;
                State.UI.Economy.Entity.TrainJobs.Add(trainJob);
            }
        }
    }

    void ReplacePresentationBuilding(int previousId, int replacementId, string targetId)
    {
        Unit previous = PresentationById(previousId);
        if (previous == null) return;
        bool selected = State.UI.Selected.Contains(previous);
        int previousPlayer = previous.Player;
        string previousType = previous.Type.Id;
        Vector3 position = previous.Position;
        RemoveSimPresentation(previous);
        Unit view = PresentationById(replacementId);
        if (view == null)
        {
            ET.Unit mirror = EtUnitWorld?.ClientUnit(replacementId);
            view = Spawn(mirror, replacementId);
            if (view != null) ApplyInitialIdle(view);
        }
        if (view != null)
        {
            if (selected) view.View.SetSelected(true);
        }
        RefreshSelection();
        RefreshHud();
        UpdateCommandCard();
        Log.Info($"[SIM-TECH] P{previousPlayer} 升级完成 {previousType} → {targetId}");
    }


    void TickSimHarvest(float delta)
    {
        foreach (Unit worker in State.Sim.AllUnits)
        {
            if (worker == null || !worker.SimAlive) continue;
            ET.War3UnitVitalsComponent vitals = worker.EtVitals;
            if (vitals != null && vitals.Harvesting)
            {
                if (!HarvestTargetVisible(vitals)) continue;
                ApplyHarvestPhase(worker, (ET.OpenWC3.Game.JassGameNatives.PlayerHarvestOrder.Phase)vitals.HarvestPhase,
                    vitals.HarvestGold);
                ApplyHarvestWork(worker, vitals);
                continue;
            }
            if (State.UI.Economy.Entity.HarvestPhase.Remove(worker))
            {
                State.UI.Economy.Entity.HarvestWork.Remove(worker.SimulationId);
                worker.View.Play("Stand");
            }
        }
    }

    bool HarvestTargetVisible(ET.War3UnitVitalsComponent vitals)
    {
        if (vitals.HarvestGold)
            return vitals.HarvestMineId != 0 && PresentationById(vitals.HarvestMineId) != null;
        return vitals.HarvestTreeId >= 0 && FindDestructable(vitals.HarvestTreeId) != null;
    }

    void CancelProductionSlot(int index)
    {
        State.SendGameCommand(new GameUiCommand(GameUiCommandKind.CancelTraining, "", index));
    }

    void CancelSelectedConstruction()
    {
        State.SendGameCommand(new GameUiCommand(GameUiCommandKind.CancelConstruction));
    }











}
