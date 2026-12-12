using PickupItemResult = ET.OpenWC3.Game.JassGameNatives.PickupItemResult;

using Godot;
using System.Collections.Generic;


namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private static float DisplayDamageBonus(Unit unit) => unit?.DamageBonus ?? 0f;

    private static float DisplayArmorOf(Unit unit) => unit?.Armor ?? 0f;

    public PickupItemResult IssueSimPickup(Unit picker, Item item, bool queue)
    {
        if (picker?.Type == null || item?.Type == null) return PickupItemResult.None;
        if (!picker.SimAlive || picker.IsBuilding || !picker.Inventory.Usable) return PickupItemResult.None;
        if (item.Owner != null || !State.Sim.GroundItems.Contains(item)) return PickupItemResult.None;
        if (item.Type is not { PowerUp: true } && !picker.Inventory.HasFreeSlot) return PickupItemResult.InventoryFull;
        if (!SendItemCommand(ET.War3ItemCommandKind.Pickup, picker, null, 0, item.Position, item.Id, queue))
            return PickupItemResult.None;
        State.Visual.World.Entity.Hud?.SetHint($"拾取 {item.Type.Value.Name}");
        return PickupItemResult.Issued;
    }

    /// <summary>拖拽落地：与命令卡丢物品同一条 Sim 订单（走到落点再脱手），不再直接改场景物品表。</summary>
    public bool DropSimItem(Unit carrier, int slot, Vector3 at)
        => SendItemCommand(ET.War3ItemCommandKind.DropItem, carrier, null, slot, at);

    /// <summary>把背包格里的物品交给友方单位：Sim 订单负责走位与移交。</summary>
    public bool GiveSimItem(Unit from, int slot, Unit to)
        => SendItemCommand(ET.War3ItemCommandKind.GiveItem, from, to, slot,
            from?.Position ?? default);

    /// <summary>卖给商店：Sim 负责按半价结算并扣掉物品。</summary>
    public bool SellSimItem(Unit seller, Unit shop, int slot)
        => SendItemCommand(ET.War3ItemCommandKind.SellItem, seller, shop, slot,
            shop?.Position ?? default);

    private void SyncItemViews()
    {
        ET.Client.War3ItemWorldComponent items = ClientScene.Entity?
            .GetComponent<ET.Client.War3ItemWorldComponent>();
        if (items == null || !items.Received) return;
        Item.ServerTick = items.Tick;

        bool changed = false;
        var seen = new HashSet<int>();
        foreach (ET.War3ItemStateInfo info in items.Items.Values)
        {
            seen.Add(info.Id);
            Item view = Item.Apply(info);
            if (info.OwnerUnitId == 0)
            {
                if (State.Sim.GroundItems.Contains(view)) continue;
                changed = true;
                CreateItemNode(view);
                DropGroundItem(view, view.Position);
                continue;
            }
            if (!State.Sim.GroundItems.Remove(view)) continue;
            changed = true;
            if (view.Node == null || !GodotObject.IsInstanceValid(view.Node)) { view.Node = null; continue; }
            view.Node.QueueFree();
            view.Node = null;
        }

        List<int> stale = null;
        foreach (int id in Item.Views.Keys)
            if (!seen.Contains(id)) (stale ??= new List<int>()).Add(id);
        if (changed) UpdateCommandCard();
        if (stale == null) return;
        foreach (int id in stale)
        {
            Item view = Item.Views[id];
            if (view != null && State.Sim.GroundItems.Remove(view)
                && view.Node != null && GodotObject.IsInstanceValid(view.Node))
            {
                view.Node.QueueFree();
                view.Node = null;
            }
            Item.Forget(id);
        }
    }


}
