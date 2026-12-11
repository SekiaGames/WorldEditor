using System;
using System.Linq;
using UnitFactory = ET.WorldEditor.Game.Legacy.UnitFactory;
namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private void UpdateUnitAnimation(float frame)
    {
        for (int index = 0; index < State.Sim.AllUnits.Count; index++)
        {
            Unit unit = State.Sim.AllUnits[index];
            if (unit?.View == null) continue;

            if (UpdateMorphTransition(unit, frame)) continue;

            if (!unit.Alive)
            {
                UpdateDeathAnimation(unit);
                continue;
            }

            if (unit.IsUnderConstruction) continue;
            if (unit.View.PrimaryTag is "Death" or "Dissipate" or "Decay")
                unit.View.Play("Stand", restart: true);
            else if (unit.IsBuilding && unit.View.PrimaryTag is "Birth" or "Upgrade")
                unit.View.Play("Stand", restart: true);
            UpdateUpgradeAnimation(unit);
            unit.View.BeginFrame(unit.EtVitals.Entity?.HarvestBundle);
            UpdateMoveAnimation(unit, frame);
        }
    }

    private static void UpdateMoveAnimation(Unit unit, float frame)
    {
        UnitSceneComponent view = unit.View;
        if (view?.Root == null || unit.IsBuilding) return;

        float dx = unit.Position.X - view.Root.Position.X;
        float dz = unit.Position.Z - view.Root.Position.Z;
        bool stepped = dx * dx + dz * dz > 0.01f;
        view.MovingHoldSeconds = stepped ? 0.15f : MathF.Max(0f, view.MovingHoldSeconds - frame);

        string tag = view.PrimaryTag;
        bool moving = view.MovingHoldSeconds > 0f;
        if (moving && tag is "Stand" or "Sleep" or "Walk") view.Refresh("Walk");
        else if (!moving && tag is "Stand" or "Walk") view.Refresh("Stand");
    }

    private bool UpdateMorphTransition(Unit unit, float frame)
    {
        int index = State.Visual.MorphTransitions.FindIndex(entry => ReferenceEquals(entry.Entity?.Unit, unit));
        if (index < 0) return false;

        MorphTransition transition = State.Visual.MorphTransitions[index].Entity;
        if (transition == null || !ReferenceEquals(unit.View, transition.View))
        {
            State.Visual.MorphTransitions[index].Entity?.Dispose();
            State.Visual.MorphTransitions.RemoveAt(index);
            return false;
        }

        transition.Remaining -= frame;
        if (unit.Alive && transition.Remaining > 0f) return true;

        State.Visual.MorphTransitions.RemoveAt(index);
        var targetScene = transition.Scene;
        transition.Dispose();
        RebuildMorphModel(unit, targetScene);
        return false;
    }

    private static void UpdateDeathAnimation(Unit unit)
    {
        UnitSceneComponent view = unit.View;
        if (view?.Root == null || unit.DeathPresentationGone) return;

        if (unit.IsHero)
        {
            if (unit.DeathElapsed < unit.DeathAnimTime)
            {
                view.PlayTimed("Death", unit.DeathAnimTime);
                return;
            }
            view.PlayTimed("Dissipate", 0f);
            return;
        }

        if (unit.IsBone)
        {
            view.PlayTimed("Decay Bone", unit.BoneDecayTime);
            return;
        }

        if (unit.DeathElapsed >= unit.DeathAnimTime)
        {
            view.PlayTimed("Decay Flesh", unit.DecayTime);
            return;
        }

        view.PlayTimed("Death", unit.DeathAnimTime);
    }

    private void UpdateUpgradeAnimation(Unit building)
    {
        if (!building.IsBuilding) return;
        foreach (ET.Client.EconomyTrainJob job in State.UI.Economy.Entity.TrainJobs.Select(jobRef => jobRef.Entity))
        {
            if (job.Kind != "upgrade" || !ReferenceEquals(job.Building, building)) continue;
            float progress = job.Total <= 0f ? 1f : 1f - job.Remaining / job.Total;
            building.View.SetUpgradeProgress(progress, UnitFactory.Get(job.TargetId)?.AnimationProperties);
            return;
        }
    }
}
