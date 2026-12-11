﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public IReadOnlyList<InventoryItemView> GetInventoryView(UnitLegacy unit)
    {
        if (unit == null) return Array.Empty<InventoryItemView>();
        List<ItemRef> slots = Inventory(unit);
        var views = new List<InventoryItemView>(slots.Count);
        for (int slot = 0; slot < slots.Count; slot++)
        {
            ItemRef item = slots[slot];
            if (item == null || item.Removed) continue;
            ItemTypeData data = GetItemRuntimeData(item);
            float cooldown = Math.Max(0f,
                (item.CooldownReadyTick - (World?.Tick ?? 0)) * World.TickSeconds);
            views.Add(new InventoryItemView(slot, item.TypeId,
                data?.GetString("Name", item.Name) ?? item.Name, item.Charges,
                item.Droppable, item.Pawnable, cooldown, item));
        }
        return views;
    }

    public bool InventoryItemUsable(UnitLegacy unit, int slot)
    {
        if (unit?.Alive != true) return false;
        List<ItemRef> items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] == null) return false;
        ItemRef item = items[slot];
        if (!unit.HasUsableInventory || ItemCooldownRemaining(item) > 0f) return false;
        ItemTypeData data = GetItemRuntimeData(item);
        if (data == null) return false;
        if (!string.IsNullOrEmpty(RuntimeItemAbilityResolution.ResolveActiveAbility(Objects, data)))
            return true;
        foreach (string id in RuntimeItemAbilityResolution.ReadAbilityIds(data))
            if (!RuntimeItemAbilityResolution.IsPassiveAbility(Objects, Objects?.GetAbility(id)))
                return true;
        return data.GetString("usable", "").Trim() == "1" || data.GetInt("usable", 0, 0, 0) != 0;
    }

    public bool HasInventoryItems(UnitLegacy unit)
    {
        if (unit == null) return false;
        List<ItemRef> slots = Inventory(unit);
        for (int slot = 0; slot < slots.Count; slot++)
            if (slots[slot] != null) return true;
        return false;
    }

    public IReadOnlyList<GroundItemView> GetGroundItems(List<GroundItemView> destination = null)
    {
        var views = destination ?? new List<GroundItemView>();
        views.Clear();
        foreach (ItemRef item in War3ItemOps.ItemEntities(World))
        {
            if (item == null || item.Removed || item.Owner != null || !item.Visible) continue;
            views.Add(BuildGroundItemView(item));
        }
        return views;
    }

    GroundItemView BuildGroundItemView(ItemRef item)
    {
        ItemTypeData data = GetItemRuntimeData(item);
        string model = data?.GetString("file", "") ?? "";
        if (string.IsNullOrWhiteSpace(model) || model == "_")
            model = @"Objects\InventoryItems\TreasureChest\treasurechest.mdl";
        float scale = Math.Max(0.01f, data?.GetFloat("scale", 0, 0, 1f) ?? 1f);
        return new GroundItemView(item.TypeId, data?.GetString("Name", item.Name) ?? item.Name,
            item.Position, item.Powerup, model, scale, Identity: item);
    }
}