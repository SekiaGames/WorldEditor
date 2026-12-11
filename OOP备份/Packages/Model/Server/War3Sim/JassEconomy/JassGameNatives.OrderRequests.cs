﻿using System;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    ref struct JassOrderRequest
    {
        internal readonly UnitLegacy UnitLegacy;
        internal readonly int OrderId;
        internal readonly UnitLegacy Target;
        internal readonly Vec2? Point;
        internal readonly int Direction;
        readonly string _name;
        readonly ReadOnlySpan<char> _trimmedName;
        string _normalized;

        internal JassOrderRequest(UnitLegacy unit, int orderId, string name, UnitLegacy target, Vec2? point)
        {
            UnitLegacy = unit;
            OrderId = orderId;
            Target = target;
            Point = point;
            _name = name;
            _normalized = null;
            ReadOnlySpan<char> nameSpan = name;
            int nameStart = 0, nameEnd = nameSpan.Length;
            while (nameStart < nameEnd && char.IsWhiteSpace(nameSpan[nameStart])) nameStart++;
            while (nameEnd > nameStart && char.IsWhiteSpace(nameSpan[nameEnd - 1])) nameEnd--;
            _trimmedName = nameSpan[nameStart..nameEnd];
            Direction = orderId != 0 ? orderId
                : JassOrderIds.Of((name ?? "").Trim().ToLowerInvariant());
        }

        internal bool NameIs(string literal)
        {
            if (_trimmedName.Length != literal.Length) return false;
            for (int i = 0; i < _trimmedName.Length; i++)
                if (char.ToLowerInvariant(_trimmedName[i]) != literal[i]) return false;
            return true;
        }

        internal string Normalized() => _normalized ??= (_name ?? "").Trim().ToLowerInvariant();
    }

    bool IssueInventorySlotOrder(UnitLegacy unit, int orderId, UnitLegacy target, Vec2? point)
    {
        int slot = orderId - 852008;
        var items = Inventory(unit);
        if (slot >= InventoryCapacity(unit) || slot >= items.Count || items[slot] == null)
            return false;
        ItemRef item = items[slot];
        ItemTypeData data = GetItemRuntimeData(item);
        if (data == null || data.GetInt("usable", 0, 0, 0) == 0) return false;
        return UseItem(unit, item, target?.Pos ?? point ?? default, targetUnit: target);
    }
}