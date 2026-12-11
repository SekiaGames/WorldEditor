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
        worker.View?.Play(phase switch
        {
            ET.OpenWC3.Game.JassGameNatives.PlayerHarvestOrder.Phase.ToResource => "Walk",
            ET.OpenWC3.Game.JassGameNatives.PlayerHarvestOrder.Phase.ToHome => "Walk",
            _ => "Stand",
        });
    }

    void ApplyHarvestWork(Unit worker, ET.War3UnitVitalsComponent vitals)
    {
        string work = vitals.WorkAnimation;
        if (string.IsNullOrEmpty(work) || worker.View == null)
        {
            State.UI.Economy.Entity.HarvestWork.Remove(worker);
            return;
        }
        string harvest = vitals.HarvestBundle ?? "";
        if (State.UI.Economy.Entity.HarvestWork.TryGetValue(worker, out var last)
            && last.Version == vitals.HarvestRestart && last.Harvest == harvest) return;
        State.UI.Economy.Entity.HarvestWork[worker] = (vitals.HarvestRestart, harvest);
        string animation = work;
        if (!string.IsNullOrEmpty(vitals.HarvestSecondary))
            animation = animation + " " + vitals.HarvestSecondary;
        worker.View.Play(animation, 1f, true, vitals.HarvestFollowup);
    }
    void ApplyPendingRally(int trainedId, Unit unit)
    {
        if (unit == null) return;
        if (!State.UI.Economy.Entity.PendingRally.Remove(trainedId, out (Unit Mine, TreeState Tree) rally)) return;
        if (rally.Mine != null)
            SendUnitOrder(ET.War3OrderKind.HarvestUnit, rally.Mine.Position, false, rally.Mine,
                new[] { unit });
        else if (rally.Tree != null)
            SendUnitOrder(ET.War3OrderKind.HarvestTree, rally.Tree.Position, false, null,
                new[] { unit }, rally.Tree.CreationNumber);
    }

    void TickSimEconomy(float delta)
    {
        TickSimTraining();
        TickSimBuilding(delta);
        TickSimRepair(delta);
        TickSimHarvest(delta);
    }





















    void TickSimRepair(float delta)
    {
        foreach (Unit worker in State.Sim.AllUnits)
        {
            if (worker == null || !worker.SimAlive || !worker.IsWorker) continue;
            ET.War3UnitVitalsComponent vitals = worker.EtVitals;
            Unit target = vitals != null && vitals.RepairTargetId != 0
                ? PresentationById(vitals.RepairTargetId) : null;
            if (target != null)
            {
                worker.Repairing = true;
                worker.RepairTarget = target;
            }
            else if (worker.Repairing)
            {
                worker.Repairing = false;
                worker.RepairTarget = null;
            }
        }
    }

    void TickSimBuilding(float delta)
    {
        foreach (Unit worker in State.Sim.AllUnits)
        {
            if (worker == null || !worker.SimAlive || !worker.IsWorker) continue;
            ET.War3UnitVitalsComponent vitals = worker.EtVitals;
            Unit site = vitals != null && vitals.BuildSiteId != 0
                ? PresentationById(vitals.BuildSiteId) : null;
            if (site != null) worker.BuildSite = site;
            else if (worker.BuildSite != null) worker.BuildSite = null;
            bool building = site != null && site.IsUnderConstruction;
            if (building == worker.BuildingNow) continue;
            worker.BuildingNow = building;
            if (worker.View != null && worker.View.MovingHoldSeconds <= 0f)
                worker.View.Play("Stand");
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
                trainJob.Building = building;
                trainJob.Kind = kind switch
                {
                    ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Research => "research",
                    ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.BuildingUpgrade => "upgrade",
                    ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Revival => "revive",
                    _ => "train",
                };
                trainJob.Type = kind is ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Training
                    or ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Revival
                    ? ET.WorldEditor.Game.Legacy.UnitFactory.Get(job.Rawcode) : null;
                trainJob.Upgrade = kind == ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Research
                    ? TechTree.Upgrade(job.Rawcode) : null;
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
        string previousType = previous.Type?.Id;
        Vector3 position = previous.Position;
        RemoveSimPresentation(previous);
        Unit view = PresentationById(replacementId);
        if (view == null)
        {
            ET.Unit mirror = EtUnitWorld?.ClientUnit(replacementId);
            ET.War3UnitIdentityComponent identity = mirror?.GetComponent<ET.War3UnitIdentityComponent>();
            string typeId = string.IsNullOrEmpty(identity?.TypeId) ? targetId : identity.TypeId;
            int team = identity?.Team ?? previousPlayer;
            view = Spawn(typeId, team, position.X, position.Z, 0f, 0f, 1f);
            if (view != null)
            {
                view.EtSimulationId = replacementId;
                ApplyInitialIdle(view);
                BindEtMirror(view, replacementId);
            }
        }
        if (view != null)
        {
            SyncSimRally(view);
            ET.War3UnitVitalsComponent vitals = view.EtVitals.Entity;
            if (vitals != null && vitals.RallyKind == (int)ET.War3RallyKind.Unit)
                view.RallyTarget = PresentationById(vitals.RallyTargetId);
            if (selected) view.View?.SetSelected(true);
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
                SyncHarvestTarget(worker, vitals);
                if (worker.GoldMine == null && worker.Tree == null) continue;
                ApplyHarvestPhase(worker, (ET.OpenWC3.Game.JassGameNatives.PlayerHarvestOrder.Phase)vitals.HarvestPhase,
                    vitals.HarvestGold);
                ApplyHarvestWork(worker, vitals);
                continue;
            }
            if (State.UI.Economy.Entity.HarvestPhase.Remove(worker))
            {
                State.UI.Economy.Entity.HarvestWork.Remove(worker);
                worker.GoldMine = null;
                worker.Tree = null;
                worker.View?.Play("Stand");
            }
        }
    }

    void SyncHarvestTarget(Unit worker, ET.War3UnitVitalsComponent vitals)
    {
        if (vitals.HarvestGold)
        {
            Unit mine = vitals.HarvestMineId != 0 ? PresentationById(vitals.HarvestMineId) : null;
            if (mine != null && !ReferenceEquals(mine, worker.GoldMine)) worker.GoldMine = mine;
            return;
        }
        if (vitals.HarvestTreeId < 0) return;
        if (worker.Tree != null && worker.Tree.CreationNumber == vitals.HarvestTreeId) return;
        TreeState tree = FindDestructable(vitals.HarvestTreeId);
        if (tree != null) worker.Tree = tree;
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
