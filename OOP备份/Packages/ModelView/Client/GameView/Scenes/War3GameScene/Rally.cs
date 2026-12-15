using GameUiCommandKind = ET.OpenWC3.Game.GameUiCommandKind;

using ET.Client;
using Godot;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    internal bool CanSetRally(Unit unit) => unit != null && unit.CanSetRally;

    /// <summary>
    /// 集结点：逐单位按 <see cref="CanSetRally"/> 过滤，返回真正吃到这条命令的单位（客户端 TryIssueRallyAt）。
    /// 混选里的其余单位由调用方继续按右键本义执行。
    /// </summary>
    internal bool TryIssueRallyAt(Vector2 screenPosition, out List<Unit> producers)
    {
        producers = new List<Unit>();
        if (!GameStartReady) return false;
        foreach (Unit unit in PresentedLiveControlled())
        {
            if (CanSetRally(unit)) producers.Add(unit);
        }
        if (producers.Count == 0) return false;

        Unit target = PickUnit(screenPosition, unit => unit.SimAlive);
        if (target != null)
        {
            return State.SendTargetCommand(GameUiCommandKind.Rally, null, target, target.Position, "", false);
        }

        TreeState tree = State.UI.Picking.Entity.PickTree(screenPosition);
        if (tree != null)
        {
            return State.SendTargetCommand(GameUiCommandKind.Rally, null, null, tree.Position, "", false,
                -1, tree.CreationNumber);
        }

        if (!TryGroundPoint(screenPosition, out Vector3 ground)) return true;
        return State.SendTargetCommand(GameUiCommandKind.Rally, null, null, ground, "", false);
    }

    private string RallyTargetLabel(Unit target)
    {
        if (target.Gold > 0) return $"采金 {target.Type.Name}";
        if (AreAllied(target.Player, State.Sim.ViewPlayer)) return $"跟随 {target.Type.Name}";
        return $"攻击 {target.Type.Name}";
    }

    internal Unit RallyUnitTarget(Unit unit)
    {
        ET.War3UnitVitalsComponent vitals = unit?.EtVitals.Entity;
        if (vitals == null || vitals.RallyKind != (int)ET.War3RallyKind.Unit) return null;
        return PresentationById((int)vitals.RallyTargetId);
    }

    internal TreeState RallyTreeOf(Unit unit)
    {
        ET.War3UnitVitalsComponent vitals = unit?.EtVitals.Entity;
        if (vitals == null || vitals.RallyKind != (int)ET.War3RallyKind.Tree) return default;
        return FindDestructable((int)vitals.RallyTargetId);
    }

    internal Vector3? RallyWorldPoint(Unit unit)
    {
        ET.War3UnitVitalsComponent vitals = unit?.EtVitals.Entity;
        if (vitals == null || vitals.RallyKind == (int)ET.War3RallyKind.None) return null;
        TreeState tree = RallyTreeOf(unit);
        if (tree != null && !TreeAlive(tree)) tree = default;
        return RallyPointPosition(new ET.OpenWC3.Vec2(vitals.RallyX, vitals.RallyY), tree);
    }

    [StaticField]
    private static readonly float RallyZOffset = ReadRallyZOffset();

    private static float ReadRallyZOffset() =>
        GeneratedTexts.TryGet("UnitsMiscData", "Misc.RallyZOffset", out string value)
        && float.TryParse(value, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float parsed)
            ? parsed : 200f;

    private Vector3 RallyPointPosition(ET.OpenWC3.Vec2 mapPoint, TreeState tree)
    {
        Vector3 world = ToWorld(mapPoint.X, mapPoint.Y);
        return tree != null
            ? new Vector3(world.X, tree.Position.Y + RallyZOffset, world.Z)
            : GroundPoint(world);
    }

    /// <summary>
    /// 集结点在地面上：ToWorld 只给 (x,0,z)，不补高度会埋进地形。
    /// 客户端 TryResolve 对地面点只用 terrainHeight；RallyZOffset 只加在
    /// "目标是树"那种 widget 位置上，加到地面点会让旗子浮空。
    /// </summary>
    private Vector3 GroundPoint(Vector3 world)
    {
        float y = State.Visual.World.Entity.Map.Entity != null ? MapWorldBuilder.HeightAt(State.Visual.World.Entity.Map.Entity.Terrain, world.X, world.Z) : 0f;
        return new Vector3(world.X, y, world.Z);
    }

    private bool TryGroundPoint(Vector2 screenPosition, out Vector3 point)
    {
        point = Vector3.Zero;
        Camera3D camera = State.Visual.Camera.Camera;
        Vector3 origin = camera.ProjectRayOrigin(screenPosition);
        Vector3 direction = camera.ProjectRayNormal(screenPosition);

        Vector3 previous = origin;
        for (float travel = 16f; travel < 20000f; travel += 16f)
        {
            Vector3 sample = origin + direction * travel;
            float height = MapWorldBuilder.HeightAt(State.Visual.World.Entity.Map.Entity.Terrain, sample.X, sample.Z);
            if (sample.Y <= height)
            {
                Vector3 low = previous;
                Vector3 high = sample;
                for (int i = 0; i < 14; i++)
                {
                    Vector3 mid = (low + high) * 0.5f;
                    if (mid.Y <= MapWorldBuilder.HeightAt(State.Visual.World.Entity.Map.Entity.Terrain, mid.X, mid.Z)) high = mid;
                    else low = mid;
                }
                point = high;
                return true;
            }
            previous = sample;
        }
        return false;
    }
}
