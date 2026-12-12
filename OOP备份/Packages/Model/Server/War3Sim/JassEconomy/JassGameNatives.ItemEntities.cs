using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    int _nextItemId = 1;

    public IReadOnlyCollection<ItemRef> ItemEntities => War3ItemOps.ItemEntities(World);

    public ItemRef CreateItemEntity(string typeCode, Vec2 position)
    {
        if (string.IsNullOrEmpty(typeCode)) return null;
        ItemTypeData data = Objects?.GetItem(typeCode);
        if (data == null) return null;
        ItemRef item = War3ItemOps.Create(World);
        item.TypeCode = typeCode;
        item.TypeId = FourCC(typeCode);
        item.Name = data.GetString("Name", typeCode);
        item.Position = position;
        item.RuntimeData = data;
        item.Level = data.GetInt("Level", 0, 0, data.GetInt("level", 0, 0, 0));
        item.Charges = ReadItemUses(data);
        item.Pawnable = data.GetInt("pawnable", 0, 0, 1) != 0;
        item.Droppable = data.GetInt("droppable", 0, 0, 1) != 0;
        item.Powerup = data.GetInt("powerup", 0, 0, 0) != 0;
        item.MaxLife = Math.Max(1f, data.GetFloat("HP", 1, 0, 1f));
        item.SpawnTick = World?.Tick ?? 0;
        item.Bonus = ItemBonusReader.Read(Objects, data);
        item.Life = item.MaxLife;
        item.NativeChargeFlags = NativeItemCharges.Initialize(item.NativeChargeFlags,
            item.Charges, data.GetInt("usable", 0, 0, 0), data.GetInt("perishable", 0, 0, 0),
            item.Droppable ? 1 : 0, item.Powerup ? 1 : 0,
            data.GetInt("sellable", 0, 0, 0), item.Pawnable ? 1 : 0);
        War3ItemOps.Register(World, item);
        return item;
    }

    public void RemoveItemEntity(ItemRef item)
    {
        if (item == null) return;
        if (item.Owner != null)
        {
            item.Owner.RemoveItemBonus(item.Bonus);
            item.Owner = null;
        }
        item.Removed = true;
        item.Visible = false;
        if (item.Owner != null && War3ItemOps.HasInventory(World, item.Owner))
        {
            List<ItemRef> slots = War3ItemOps.Inventory(World, item.Owner);
            for (int slot = 0; slot < slots.Count; slot++)
                if (ReferenceEquals(slots[slot], item))
                    War3ItemOps.SetSlot(World, item.Owner, slot, null);
        }
        item.Owner = null;
        item.Slot = -1;
        War3ItemOps.Deregister(World, item);
    }

    void RepairInventorySlots(UnitLegacy unit, List<ItemRef> slots)
    {
        foreach (ItemRef candidate in War3ItemOps.ItemEntities(World))
        {
            if (candidate?.Owner != unit || candidate.Slot < 0 || candidate.Slot >= slots.Count) continue;
            if (ReferenceEquals(slots[candidate.Slot], candidate)) continue;
            slots[candidate.Slot] = candidate;
        }
    }

    public bool TryAddInventoryItem(UnitLegacy unit, ItemRef item, int requestedSlot,
        bool allowFullStackMerge)
    {
        if (unit?.Alive != true || item == null || item.Removed) return false;
        List<ItemRef> slots = Inventory(unit);
        if (slots.Count == 0) return false;
        RepairInventorySlots(unit, slots);
        if (requestedSlot < 0)
        {
            requestedSlot = -1;
            for (int slot = 0; slot < slots.Count; slot++)
                if (slots[slot] == null) { requestedSlot = slot; break; }
            if (requestedSlot < 0)
            {
                if (!allowFullStackMerge) return false;
                for (int slot = 0; slot < slots.Count; slot++)
                {
                    ItemRef existing = slots[slot];
                    if (existing == null || existing.TypeId != item.TypeId
                        || existing.Charges <= 0 || item.Charges <= 0) continue;
                    existing.Charges += item.Charges;
                    RemoveItemEntity(item);
                    return true;
                }
                return false;
            }
        }
        else if (requestedSlot >= slots.Count || slots[requestedSlot] != null)
        {
            return false;
        }
        bool alreadyEquipped = ReferenceEquals(item.Owner, unit);
        if (item.Owner != null && !alreadyEquipped) item.Owner.RemoveItemBonus(item.Bonus);
        for (int slot = 0; slot < slots.Count; slot++)
            if (ReferenceEquals(slots[slot], item)) slots[slot] = null;
        slots[requestedSlot] = item;
        item.Owner = unit;
        item.Slot = requestedSlot;
        item.Visible = false;
        if (!alreadyEquipped) unit.ApplyItemBonus(item.Bonus);
        return true;
    }

    public bool RemoveInventoryItemAt(UnitLegacy unit, ItemRef item, Vec2 dropPosition)
    {
        if (unit == null || item == null || !ReferenceEquals(item.Owner, unit)) return false;
        List<ItemRef> slots = War3ItemOps.Inventory(World, unit);
        int slot = slots.IndexOf(item);
        if (slot < 0) return false;
        War3ItemOps.SetSlot(World, unit, slot, null);
        item.Owner = null;
        item.Slot = -1;
        item.Visible = true;
        item.Position = dropPosition;
        unit.RemoveItemBonus(item.Bonus);
        return true;
    }

    public int InventoryItemIdAt(UnitLegacy unit, int slot)
    {
        List<ItemRef> slots = Inventory(unit);
        if (slot < 0 || slot >= slots.Count) return -1;
        return slots[slot]?.ItemId ?? -1;
    }

    public int InventorySlotCount(UnitLegacy unit) => Inventory(unit).Count;

    public void FireItemPickedUp(UnitLegacy unit, ItemRef item)
    {
        if (unit?.World == null || item == null) return;
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.ItemPickedUp,
            Source = unit,
            Target = unit,
            TriggerUnit = unit,
            ManipulatedItem = item,
        });
    }
}
