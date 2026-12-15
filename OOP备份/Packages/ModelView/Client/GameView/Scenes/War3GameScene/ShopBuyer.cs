using Godot;
using ET.Client;
using System;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private const string ShopBuyerArt = @"Abilities\Spells\Other\Aneu\AneuTarget.tscn";
    private const string ShopBuyerIcon = @"ReplaceableTextures\CommandButtons\BTNSelectUnit.blp";
    [StaticField]
    private static readonly string[] ShopSelectionCodes = { "Aneu", "Ane2", "Aall" };


    internal Unit ShopBuyerOf(Unit shop)
    {
        if (shop?.Type == null) return null;
        if (State.UI.ShopBuyers.TryGetValue(shop.SimulationId, out int buyerId))
        {
            Unit buyer = State.UnitById(buyerId);
            if (CanServeShop(shop, buyer)) return buyer;
            State.UI.ShopBuyers.Remove(shop.SimulationId);
        }
        Unit auto = FindShopBuyer(shop);
        if (auto != null) State.UI.ShopBuyers[shop.SimulationId] = auto.SimulationId;
        return auto;
    }

    private static float ShopBuyerRange(Unit shop)
    {
        ET.War3UnitVitalsComponent vitals = shop?.EtVitals.Entity;
        float range = vitals?.PurchaseRange ?? 0f;
        return range > 0f ? range : 600f;
    }

    private bool CanServeShop(Unit shop, Unit buyer)
    {
        if (buyer == null || !buyer.SimAlive || buyer.Removed) return false;
        if (!buyer.Inventory.Usable || !CanControl(buyer)) return false;
        return (buyer.Position - shop.Position).Length() <= ShopBuyerRange(shop);
    }

    private Unit FindShopBuyer(Unit shop)
    {
        if (shop == null) return null;
        float range = ShopBuyerRange(shop);
        Unit best = null;
        float bestDistance = float.MaxValue;
        int bestPriority = int.MaxValue;
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (unit == null || !unit.SimAlive || unit.Removed || !unit.Inventory.Usable) continue;
            if (!CanControl(unit)) continue;
            float distance = (unit.Position - shop.Position).Length();
            if (distance > range) continue;
            int priority = (unit.Player == State.Sim.ViewPlayer ? 0 : 2) + (unit.IsHero ? 0 : 1);
            if (priority > bestPriority || priority == bestPriority && distance >= bestDistance) continue;
            best = unit;
            bestDistance = distance;
            bestPriority = priority;
        }
        return best;
    }

    private string ShopSelectionCode(Unit shop)
    {
        if (shop == null) return null;
        IReadOnlyList<ET.War3AbilityStateInfo> abilities = shop.AcquiredAbilities;
        if (abilities == null) return null;
        foreach (ET.War3AbilityStateInfo ability in abilities)
        {
            foreach (string wanted in ShopSelectionCodes)
                if (string.Equals(ability.BaseCode, wanted, StringComparison.OrdinalIgnoreCase))
                    return ability.Rawcode;
        }
        return null;
    }

    internal bool IsShopSelectionCommand(Unit shop, string payload)
    {
        if (shop?.Type == null || string.IsNullOrEmpty(payload)) return false;
        if (!shop.IsBuilding && !shop.Type.IsShop && !shop.Type.SellsUnits) return false;
        string code = ShopSelectionCode(shop);
        return code != null && string.Equals(code, payload, StringComparison.OrdinalIgnoreCase);
    }

    internal bool PickShopBuyerAt(Unit shop, Vector2 screen)
    {
        Unit target = PickUnit(screen, unit => unit.SimAlive && !unit.Removed
            && unit.Inventory.Usable && CanControl(unit));
        if (target == null)
        {
            State.Visual.World.Entity.Hud?.SetHint("必须选择一个有物品栏的己方单位。");
            return true;
        }
        float range = ShopBuyerRange(shop);
        if ((target.Position - shop.Position).Length() > range)
        {
            State.Visual.World.Entity.Hud?.SetHint($"{target.Type.Name} 离 {shop.Type.Name} 太远（{range:0}）");
            return true;
        }
        State.UI.ShopBuyers[shop.SimulationId] = target.SimulationId;
        State.Visual.World.Entity.Hud?.SetHint($"{shop.Type.Name} 的购买目标：{target.Type.Name}");
        ShowShopBuyerMarker(target);
        UpdateCommandCard();
        return true;
    }

    private void ShowShopBuyerMarker(Unit buyer)
    {
        ClearShopBuyerMarker();
        if (buyer == null || buyer.View.Root == null || !GodotObject.IsInstanceValid(buyer.View.Root)) return;
        PackedScene scene = Assets.LoadScene(War3Paths.ToResource(ShopBuyerArt));
        if (scene == null) return;
        var marker = scene.Instantiate<Node3D>();
        marker.Name = "shop_buyer_marker";
        AddChild(marker);
        UnitSceneComponent.ApplyTeamColorTo(marker,
            UnitSceneComponent.ColorOf(buyer.TeamColorIndex), buyer.TeamColorIndex);
        State.UI.ShopBuyerMarker = marker;
        State.UI.ShopBuyerMarkedId = buyer != null ? buyer.SimulationId : 0;
        PlaceShopBuyerMarker();
    }

    private void ClearShopBuyerMarker()
    {
        if (State.UI.ShopBuyerMarker != null && GodotObject.IsInstanceValid(State.UI.ShopBuyerMarker))
            State.UI.ShopBuyerMarker.QueueFree();
        State.UI.ShopBuyerMarker = null;
        State.UI.ShopBuyerMarkedId = 0;
    }

    private void PlaceShopBuyerMarker()
    {
        if (State.UI.ShopBuyerMarker == null || !GodotObject.IsInstanceValid(State.UI.ShopBuyerMarker)) return;
        Unit buyer = State.UnitById(State.UI.ShopBuyerMarkedId);
        if (buyer == null || !buyer.SimAlive || buyer.Removed)
        {
            ClearShopBuyerMarker();
            return;
        }
        float height = buyer.View.Height;
        State.UI.ShopBuyerMarker.Position = buyer.Position + new Vector3(0f, height + 60f, 0f);
        Camera3D camera = State.Visual.Camera.Camera;
        if (camera == null) return;
        Vector3 toCamera = camera.GlobalPosition - State.UI.ShopBuyerMarker.GlobalPosition;
        State.UI.ShopBuyerMarker.Rotation = new Vector3(0f, Mathf.Atan2(toCamera.X, toCamera.Z), 0f);
    }


    private void TickShopBuyerMarker(float delta)
    {
        State.UI.ShopBuyerClock += delta;
        if (State.UI.ShopBuyerClock < 0.2f)
        {
            PlaceShopBuyerMarker();
            return;
        }
        State.UI.ShopBuyerClock = 0f;
        Unit shop = PrimarySelection();
        Unit buyer = shop?.Type != null && shop.Type.IsShop ? ShopBuyerOf(shop) : null;
        if (buyer == null)
        {
            ClearShopBuyerMarker();
            return;
        }
        if (buyer.SimulationId != State.UI.ShopBuyerMarkedId) ShowShopBuyerMarker(buyer);
        else PlaceShopBuyerMarker();
    }

    internal void AddShopBuyerCommand(List<CommandEntry> commands, Unit shop)
    {
        if (commands == null || shop?.Type == null) return;
        string code = ShopSelectionCode(shop);
        if (code == null) return;
        foreach (CommandEntry entry in commands)
            if (entry != null && entry.SlotIndex == UI.CommandCardBuilder.SlotCount - 1)
                return;
        commands.Add(new CommandEntry
        {
            Id = code,
            Name = "指定目标单位",
            Tooltip = "选择一个有物品栏的己方单位，让这家商店把买到的物品交给它。",
            Kind = ET.Fdf.UiCommandKind.Ability,
            Payload = code,
            SlotIndex = UI.CommandCardBuilder.SlotCount - 1,
            Icon = TechTree.Icon(ShopBuyerIcon),
            Enabled = true,
            Routed = true,
        });
    }
}
