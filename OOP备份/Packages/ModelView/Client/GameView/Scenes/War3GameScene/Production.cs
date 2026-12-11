using UnitFactory = ET.WorldEditor.Game.Legacy.UnitFactory;
using ET.WorldEditor.Game.Legacy;

using Godot;
using System;
using War3PathLayer = ET.Client.War3PathLayer;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{

    private int CountBuildings(PlayerSlot slot, string typeId)
    {
        int count = 0;
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (unit == null || !unit.SimAlive || unit.Player != slot.Id) continue;
            if (!unit.IsBuilding) continue;
            if (!string.Equals(unit.Type?.Id, typeId, StringComparison.OrdinalIgnoreCase)) continue;
            count++;
        }
        return count;
    }

    private Unit FindUnitAt(Vector3 point)
    {
        foreach (Unit unit in State.Sim.AllUnits)
            if (unit != null && unit.SimAlive
                && (unit.Position - point).LengthSquared() < 1f) return unit;
        return null;
    }

    internal void ShowPurchaseResult(Unit shop, string itemId, string reason)
    {
        if (shop?.Type == null || string.IsNullOrEmpty(itemId)) return;
        bool bought = string.IsNullOrEmpty(reason);
        int buyerPlayer = State.Sim.ViewPlayer;
        War3UnitType unitType = UnitFactory.Get(itemId);
        if (unitType != null)
        {
            if (bought)
            {
                PlayVoice(shop, "Ready");
                Log.Info($"[SHOP] P{buyerPlayer} 在 {shop.Type.Name} 买了 {unitType.Name}"
                    + $"（-{unitType.GoldCost}金/-{unitType.LumberCost}木）");
                RefreshHud();
                UpdateCommandCard();
                return;
            }
            PlayerSlot slot = Slot(buyerPlayer);
            string sound = reason switch
            {
                "no-resources" => slot != null ? NoResourceKey(slot, unitType) : "NoGoldSound",
                "food" => "NoFoodSound",
                _ => "InterfaceError",
            };
            string hint = reason switch
            {
                "no-stock" => "没货",
                "hero-limit" => "英雄已到上限 3",
                "hero-type-limit" => $"已经有 {unitType.Name} 了（同名英雄上限 1）",
                "no-nearby-buyer" => $"没有己方单位在 {ShopPurchaseRange(shop):0} 范围内",
                "requirements" => "缺少前置建筑",
                "food" => $"人口不足（需要 {unitType.FoodUsed}，当前 {FoodUsedOf(buyerPlayer)}/{FoodCapOf(buyerPlayer)}）",
                "no-resources" => $"资源不足（需要 {unitType.GoldCost}金/{unitType.LumberCost}木，当前 {GoldOf(buyerPlayer)}/{LumberOf(buyerPlayer)}）",
                "spawn-failed" => $"{unitType.Name} 模型缺失",
                "cannot-trade" => "不能在此商店交易",
                _ => "无法购买",
            };
            RejectUnitPurchase(shop, buyerPlayer, itemId, hint, sound);
            return;
        }

        if (ItemCatalog.Get(itemId) is not { } type) return;
        if (bought)
        {
            State.Visual.World.Entity.Hud?.SetHint($"{shop.Type.Name}：买入 {type.Name}"
                + $"（-{type.GoldCost} 金 / {type.LumberCost} 木）");
            RefreshHud();
            return;
        }
        string itemReason = string.IsNullOrEmpty(reason) ? "unavailable" : reason;
        if (itemReason == "inventory-full")
            PlayUiSound("InventoryFullSound", State.Visual.Camera.Target, State.Sim.ViewPlayer);
        State.Visual.World.Entity.Hud?.SetHint(itemReason switch
        {
            "inventory-full" => $"{type.Name}：物品栏已满",
            "no-receiver" => $"需要己方单位在 {shop.Type.Name} 的购买范围内",
            "no-resources" => GoldOf(buyerPlayer) < type.GoldCost
                ? $"{type.Name} 需要 {type.GoldCost} 金，当前 {GoldOf(buyerPlayer)} 金"
                : $"{type.Name} 需要 {type.LumberCost} 木，当前 {LumberOf(buyerPlayer)} 木",
            "requirements" => $"{type.Name}：尚未满足购买条件",
            "cannot-trade" => $"不能在 {shop.Type.Name} 交易",
            _ => $"{type.Name} 现在买不了",
        });
    }

    private string NoResourceKey(PlayerSlot slot, War3UnitType type)
    {
        if (GoldOf(slot.Id) < type.GoldCost) return "NoGoldSound";
        if (LumberOf(slot.Id) < type.LumberCost) return "NoLumberSound";
        return "NoFoodSound";
    }

    private void PlayNoResourceSound(PlayerSlot slot, War3UnitType type)
        => PlayUiSound(NoResourceKey(slot, type), State.Visual.Camera.Target, State.Sim.ViewPlayer);

    private bool RejectUnitPurchase(Unit shop, int player, string unitId, string reason,
        string sound = "InterfaceError")
    {
        if (sound != null) PlayUiSound(sound, State.Visual.Camera.Target, State.Sim.ViewPlayer);
        State.Visual.World.Entity.Hud?.SetHint($"{shop?.Type?.Name} 买不了 {unitId}：{reason}");
        Log.Info($"[SHOP] P{player} 在 {shop?.Type?.Name} 买 {unitId} 失败：{reason}");
        return false;
    }

    private static float ShopPurchaseRange(Unit shop)
    {
        ET.War3UnitVitalsComponent vitals = shop?.EtVitals.Entity;
        float range = vitals?.PurchaseRange ?? 0f;
        return range > 0f ? range : 600f;
    }

    private bool HasPendingUpgrade(Unit building)
    {
        if (Slot(building.Player) == null) return false;
        PlayerSlot slot = Slot(building.Player);
        foreach (string candidate in building.Type.UpgradeTo)
        {
            if (CountBuildings(slot, candidate) > 0) continue;
            return true;
        }
        return false;
    }

    /// <summary>建筑落地高度：水面层取水面，两栖且水里没被堵也取水面，其余取地形高度。</summary>
    private float SurfaceHeightOf(War3UnitType type, float worldX, float worldZ)
    {
        if (State.Visual.World.Entity.Map.Entity?.Terrain.Corners == null || type == null) return 0f;
        War3PathLayer layer = type.PathingLayer;
        SimWar3Pathfinding pathfinding = State.Visual.World.Entity.PathQuery.Entity;
        if (layer == War3PathLayer.Water
            || (layer == War3PathLayer.Amphibious && pathfinding != null
                && !pathfinding.IsBlockedWorld(worldX, worldZ, War3PathLayer.Water)))
        {
            return State.Visual.TerrainBuilder.WaterHeightAt(State.Visual.World.Entity.Map.Entity.Terrain, worldX, worldZ);
        }
        return MapWorldBuilder.HeightAt(State.Visual.World.Entity.Map.Entity.Terrain, worldX, worldZ);
    }
}
