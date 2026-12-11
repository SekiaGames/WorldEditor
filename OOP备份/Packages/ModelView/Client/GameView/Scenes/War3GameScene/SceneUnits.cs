using UnitFactory = ET.WorldEditor.Game.Legacy.UnitFactory;
using ET.WorldEditor.Game.Legacy;
using Godot;
using System;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private Unit FindHall(int player)
    {
        Unit fallback = null;
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (!unit.SimAlive || unit.Player != player || !unit.IsBuilding) continue;
            if (unit.Type.FoodMade > 0 && unit.Type.Trains.Length > 0) return unit;
            if (fallback == null && unit.Type.Trains.Length > 0) fallback = unit;
        }
        return fallback;
    }

    private static bool IsGoldMineType(War3UnitType type)
    {
        if (type == null || !type.IsBuilding || type.CanAttack) return false;
        string id = type.Id ?? "";
        return id.StartsWith("ngol", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("egol", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("ugol", StringComparison.OrdinalIgnoreCase);
    }



    internal IReadOnlyList<Item> GroundItems => State.Sim.GroundItems;

    private void DropGroundItem(Item item, Vector3 position)
    {
        if (item == null) return;
        item.SetOnGround(GroundPoint(position));
        if (!State.Sim.GroundItems.Contains(item)) State.Sim.GroundItems.Add(item);
    }




    /// <summary>顶栏「空闲工人」下拉：按分类取本玩家农民。</summary>
    private IReadOnlyList<Unit> WorkerUiCandidates()
    {
        var workers = new List<Unit>();
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (unit == null || !unit.SimAlive || unit.Removed) continue;
            if (unit.Player == State.Sim.ViewPlayer && unit.Is(ET.OpenWC3.Classification.Peon)) workers.Add(unit);
        }
        return workers;
    }

    /// <summary>给新落地的物品建模型节点（掉落与手动摆放共用）。</summary>
    private void CreateItemNode(Item item)
    {
        if (item?.Type == null || item.Node != null) return;

        PackedScene scene = Assets.LoadScene(item.Type.Value.ModelPath);
        if (scene == null) return;

        var node = scene.Instantiate<Node3D>();
        node.Position = GroundPoint(item.Position);
        node.Scale = Vector3.One * item.Type.Value.Scale;
        node.Name = $"item_{item.Type.Value.Id}_{State.Sim.ItemSerial++}";
        AddChild(node);
        item.Node = node;
        BeginGroundItemBirth(item);
        float extent = MeasureItemExtent(node);
        item.ShadowSize = (extent > 0f ? Mathf.Max(8f, extent) : 48f)
            * Mathf.Max(0.25f, item.Type.Value.Scale);
    }

    private static float MeasureItemExtent(Node3D node)
    {
        bool found = false;
        Vector3 min = Vector3.Zero;
        Vector3 max = Vector3.Zero;
        Collect(node, Transform3D.Identity, ref found, ref min, ref max);
        return found ? Mathf.Max(max.X - min.X, max.Z - min.Z) : 0f;

        static void Collect(Node current, Transform3D transform,
            ref bool found, ref Vector3 min, ref Vector3 max)
        {
            foreach (Node child in current.GetChildren())
            {
                if (child is not Node3D child3D) continue;
                Transform3D childTransform = transform * child3D.Transform;
                if (child3D is MeshInstance3D mesh && mesh.Mesh != null)
                {
                    Aabb aabb = mesh.GetAabb();
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var offset = new Vector3(
                            (corner & 1) != 0 ? aabb.Size.X : 0f,
                            (corner & 2) != 0 ? aabb.Size.Y : 0f,
                            (corner & 4) != 0 ? aabb.Size.Z : 0f);
                        Vector3 point = childTransform * (aabb.Position + offset);
                        if (!found)
                        {
                            min = point;
                            max = point;
                            found = true;
                        }
                        else
                        {
                            min = new Vector3(Mathf.Min(min.X, point.X), Mathf.Min(min.Y, point.Y), Mathf.Min(min.Z, point.Z));
                            max = new Vector3(Mathf.Max(max.X, point.X), Mathf.Max(max.Y, point.Y), Mathf.Max(max.Z, point.Z));
                        }
                    }
                }
                Collect(child3D, childTransform, ref found, ref min, ref max);
            }
        }
    }

    private void OnItemSpawned(Item item) => CreateItemNode(item);

    private void OnItemPickedUp(Unit unit, Item item)
    {
        BeginGroundItemDeparture(item);
        if (CurrentStage != LoadingStage.Complete) return;
        PlayPowerupSound(item);
        PlayUiSound("ItemGet");
    }

    /// <summary>Powerup 子能力的 Effectsound 标签（原版：符文/守卫等为 PowerupSound，金袋/木堆为 ReceiveGold/ReceiveLumber）。</summary>
    private void PlayPowerupSound(Item item)
    {
        if (item?.Type == null || !item.Type.Value.PowerUp) return;
        foreach (string raw in item.Type.Value.AbilList.Split(',', ';', StringSplitOptions.TrimEntries))
        {
            if (raw.Length < 4) continue;
            string label = AbilityCatalog.FuncField(raw[..4], "Effectsound");
            if (string.IsNullOrWhiteSpace(label) || label is "_" or "-") continue;
            PlayUiSound(label);
            return;
        }
    }

    private void OnItemDropped(Unit unit, Item item)
    {
        if (CurrentStage != LoadingStage.Complete) return;
        PlayUiSound("ItemDrop");
    }


    private Unit Spawn(string id, int player, float worldX, float worldZ, float yaw, float hp, float entryScale, int gold = 0)
    {
        War3UnitType type = UnitFactory.Get(id);
        if (type == null) return null;

        PackedScene scene = Assets.LoadScene(type.ModelPath);
        if (scene == null)
        {
            Log.Warning($"[GAME] 缺模型 {id} -> {type.ModelPath}");
            return null;
        }

        float worldY = SurfaceHeightOf(type, worldX, worldZ);
        float scale = type.ModelScale * (entryScale > 0f ? entryScale : 1f);

        UnitSceneComponent view = UnitSceneComponent.Create(State.Root(), scene, player, scale, type.IsBuilding, type.ModelPath, State.Visual.SceneLighting.Entity?.Units ?? SceneLight.Fallback, State.Visual.FogConfig);
        view.Root.Position = new Vector3(worldX, worldY, worldZ);
        view.Root.Rotation = new Vector3(0f, yaw, 0f);
        view.Root.Name = $"{id}_{State.Sim.AllUnits.Count}";
        AddChild(view.Root);

        float maxHp = type.Hp;
        if (hp > 0f) maxHp = hp <= 100f ? type.Hp * hp / 100f : hp;

        var unit = new Unit
        {
            Type = type,
            Player = player,
            Position = view.Root.Position,
            Facing = yaw,
            Hp = maxHp,
            MaxHp = maxHp,
            IsBuilding = type.IsBuilding,
            Gold = IsGoldMineType(type) ? gold : 0,
            Home = view.Root.Position,
            IsHero = type.IsHero,
            SelectionPriority = type.SelectionPriority,
            Level = 1,
            Strength = type.Strength,
            Agility = type.Agility,
            Intelligence = type.Intelligence,
            AutoCast = player != State.Sim.ViewPlayer,
            View = view,
        };

        view.Owner = unit;

        if (type.IsHero)
        {
            unit.MaxHp = GameplayConfig().HeroMaxLife(type.Hp, unit.Strength);
            unit.Hp = unit.MaxHp;
            unit.MaxMana = GameplayConfig().HeroMaxMana(unit.Intelligence);
            unit.Mana = unit.MaxMana;
            unit.SkillPoints = 1;
        }
        else if (type.ManaMax > 0f)
        {
            unit.MaxMana = type.ManaMax;
            unit.Mana = Mathf.Min(type.ManaMax, type.ManaStart);
        }

        State.Sim.AllUnits.Add(unit);
        return unit;
    }


    /// <summary>物编写 hpxe 与 hphx 共用 phoenix 模型，蛋形态用导出时单独拆出来的 RuntimePhoenixEggBuff 场景。</summary>
    private static string ModelSceneOf(War3UnitType type)
    {
        if (type == null) return null;
        if (string.Equals(type.Id, "hpxe", StringComparison.OrdinalIgnoreCase))
        {
            string egg = PathResolve.ModelScene("Units/Human/Phoenix/RuntimePhoenixEggBuff");
            if (egg != null) return egg;
        }
        return type.ModelPath;
    }

    /// <summary>变形：有 Morph 序列就先在旧模型上播完再重建，没有就直接重建。</summary>
    private void OnUnitMorphed(Unit unit, bool reverseForm)
    {
        if (unit?.View == null || unit.Type == null) return;

        PackedScene scene = Assets.LoadScene(ModelSceneOf(unit.Type));
        if (scene == null)
        {
            Log.Warning($"[MORPH] 缺模型 {unit.Type.Id} -> {unit.Type.ModelPath}");
            return;
        }

        if (FinishMorphTransition(unit, scene)) return;

        (string sequence, float seconds) = unit.SimAlive
            ? unit.View.PlayMorphTransition(reverseForm)
            : (null, 0f);
        if (seconds <= 0.01f)
        {
            RebuildMorphModel(unit, scene);
            return;
        }

        MorphTransition transition = State.AddChild<MorphTransition>();
        transition.Unit = unit;
        transition.View = unit.View;
        transition.Scene = scene;
        transition.Remaining = seconds;
        State.Visual.MorphTransitions.Add(transition);
        Log.Info($"[MORPH] {unit.Type.Id} 播 {sequence} {seconds:0.00}s 后重建模型");
    }



    /// <summary>连续变形：上一次挂起的重建先结算掉，再按新形态重新起播。</summary>
    private bool FinishMorphTransition(Unit unit, PackedScene scene)
    {
        int index = State.Visual.MorphTransitions.FindIndex(entry => ReferenceEquals(entry.Entity?.Unit, unit));
        if (index < 0) return false;
        State.Visual.MorphTransitions[index].Entity?.Dispose();
        State.Visual.MorphTransitions.RemoveAt(index);
        RebuildMorphModel(unit, scene);
        return true;
    }

    private void DropMorphTransitions(Unit unit)
    {
        for (int index = State.Visual.MorphTransitions.Count - 1; index >= 0; index--)
        {
            if (!ReferenceEquals(State.Visual.MorphTransitions[index].Entity?.Unit, unit)) continue;
            State.Visual.MorphTransitions[index].Entity?.Dispose();
            State.Visual.MorphTransitions.RemoveAt(index);
        }
    }

    private void RebuildMorphModel(Unit unit, PackedScene scene)
    {
        if (unit?.View == null || unit.Type == null || scene == null) return;

        Vector3 position = unit.View.Root.Position;
        float yaw = unit.View.Root.Rotation.Y;
        bool selected = State.UI.Selected.Contains(unit);

        unit.View.Destroy();

        UnitSceneComponent view = UnitSceneComponent.Create(State.Root(), scene, unit.Player,
            unit.Type.ModelScale, unit.Type.IsBuilding, unit.Type.ModelPath,
            State.Visual.SceneLighting.Entity?.Units ?? SceneLight.Fallback, State.Visual.FogConfig);
        view.Root.Position = position;
        view.Root.Rotation = new Vector3(0f, yaw, 0f);
        view.Root.Name = $"morph_{unit.Type.Id}_{State.Sim.MorphSerial++}";
        AddChild(view.Root);

        view.Owner = unit;
        unit.View = view;
        view.SetSelected(selected);
        view.Play(unit.SimAlive ? "Stand" : "Death");

        string puff = @"Abilities\Spells\Human\Polymorph\PolyMorphDoneGround.mdl";
        if (PathResolve.ModelScene(puff) != null)
            AddSimArts(new[] { puff }, null, null, null, position, true, 0, 1.2f);

        Log.Info($"[MORPH] {unit.Type.Id} 重建模型 {(selected ? "（选中中）" : "")}"
            + $" 生命 {unit.Hp:0}/{unit.MaxHp:0}");
    }

    /// <summary>驻军/载具里的单位不能再被选中：进了地洞就从选中列表里摘掉。</summary>
    private void PruneCargoedSelection()
    {
        if (State.UI.Selected.Count == 0) return;
        for (int index = State.UI.Selected.Count - 1; index >= 0; index--)
        {
            Unit unit = State.UI.Selected[index];
            if (unit == null) State.UI.Selected.RemoveAt(index);
            else if (unit.CargoHolder != null) DropFromSelection(unit);
        }
    }

    /// <summary>骑乘合成 / 分离把单位从世界上拿掉：模型与选中列表同步清掉，避免残留空节点。</summary>
    private void OnUnitRemoved(Unit unit)
    {
        if (unit == null) return;

        DropFromSelection(unit);
        State.Sim.AllUnits.Remove(unit);
        DropMorphTransitions(unit);
        unit.View?.Destroy();
        unit.View = null;

        Log.Info($"[UNIT] {unit.Type?.Id ?? "?"} 已离场（骑乘/分离）");
    }
}
