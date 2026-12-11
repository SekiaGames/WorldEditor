﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public void CopyIllusionInventory(UnitLegacy source, UnitLegacy image)
    {
        List<ItemRef> inventory = Inventory(source);
        if (inventory.Count == 0)
        {
            image.ApplyItemBonus(source.ItemBonuses);
            return;
        }
        int capacity = InventoryCapacity(image);
        for (int slot = 0; slot < Math.Min(capacity, inventory.Count); slot++)
        {
            ItemRef original = inventory[slot];
            if (original == null || original.Removed) continue;
            // 52b7a0 skips exhausted finite-use items, retains empty slots,
            // and assigns each new item's charges only after successful equip.
            if (ItemChargesExhausted(original)) continue;
            ItemRef copy = CreateItem(original.TypeId, image.Pos);
            if (copy == null) continue;
            copy.IsIllusionCopy = true;
            if (!AddItem(image, copy, slot, fireEvent: false, allowFullStackMerge: false))
            { RemoveItem(copy); continue; }
            copy.Charges = original.Charges;
        }
    }

    bool ItemChargesExhausted(ItemRef item)
    {
        ItemTypeData data = GetItemRuntimeData(item);
        return data != null
            && data.GetInt("usable", 0, 0, 0) != 0
            && data.GetInt("uses", 0, 0, 0) > 0
            && item.ChargesConsumed && item.Charges <= 0;
    }
}