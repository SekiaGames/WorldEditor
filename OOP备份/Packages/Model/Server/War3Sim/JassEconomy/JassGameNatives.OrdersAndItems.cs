using System;
using System.Collections.Generic;
using System.Linq;
using ET.OpenWC3.War3Formats.Jass;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public bool IssueOrder(UnitLegacy unit, int orderId, string orderName, UnitLegacy target, Vec2? point)
    {
        if (unit?.Alive != true) return false;
        if (orderId is >= 852008 and <= 852013)
            return this.IssueInventorySlotOrder(unit, orderId, target, point);
        var request = new JassOrderRequest(unit, orderId, orderName, target, point);
        if (this.TryIssueControlOrder(ref request) is bool controlResult) return controlResult;
        if (this.TryIssueFormOrder(ref request) is bool formResult) return formResult;
        if (target != null) return this.IssueUnitTargetOrder(ref request);
        if (point.HasValue) return this.IssuePointTargetOrder(ref request);
        return JassOrderImmediateSystem.IssueImmediateOrder(this, ref request);
    }

    internal ItemRef CreateItem(int typeId, Vec2 position) => this.CreateItemEntity(this.Rawcode(typeId), position);

    internal bool AddItem(UnitLegacy unit, ItemRef item, int requestedSlot = -1, bool fireEvent = true,
        bool allowFullStackMerge = true)
    {
        if (unit?.Alive != true || !unit.HasUsableInventory || item == null
            || item.Removed || War3ItemOps.IsConsuming(World, item)) return false;
        if (item.IsIllusionCopy && (item.Owner != null || !unit.IsIllusion)) return false;
        if (item.Powerup && !InventoryGrantsItemAbilities(unit)) return false;
        if (item.Powerup && InventoryGrantsItemAbilities(unit))
        {
            if (item.Owner != null)
            {
                List<ItemRef> previous = Inventory(item.Owner);
                int previousSlot = previous.IndexOf(item);
                if (previousSlot >= 0) previous[previousSlot] = null;
                item.Owner = null;
            }
            item.Owner = unit;
            item.PlayerId = unit.PlayerId;
            item.Position = unit.Pos;
            bool used = this.UseItem(unit, item, beforeConsume: fireEvent
                ? () => EventBus.Fire(World, new EventContext
                {
                    Event = GameEvent.ItemPickedUp,
                    Source = unit,
                    Target = unit,
                    ManipulatedItem = item,
                })
                : null);
            if (!used && item.Owner == unit) item.Owner = null;
            return true;
        }
        if (!this.TryAddInventoryItem(unit, item, requestedSlot, allowFullStackMerge)) return false;
        if (fireEvent) this.FireItemPickedUp(unit, item);
        return true;
    }

    internal void RemoveItem(ItemRef item)
    {
        if (item == null || item.Removed) return;
        this.RemoveItemEntity(item);
    }

    internal bool InventoryGrantsItemAbilities(UnitLegacy unit) => InventoryDataFlag(unit, "DataC");

    bool InventoryDataFlag(UnitLegacy unit, string field)
    {
        if (unit == null) return false;
        var abilities = unit.Abilities.Items;
        for (int i = 0; i < abilities.Count; i++)
        {
            Ability ability = abilities[i];
            string code = (ability.ObjectData?.GetString("code", ability.ObjectData.BaseId)
                ?? ability.Rawcode)?.Trim();
            if (string.Equals(code, "AInv", StringComparison.OrdinalIgnoreCase))
                return RuntimeAbilityNumbers.ReadFloat(ability.ObjectData, field,
                    Math.Max(1, ability.Level), 0) != 0;
        }
        return false;
    }

    internal static int ReadItemUses(ItemTypeData data)
    {
        string raw = data?.GetString("uses", 0, 0) ?? string.Empty;
        raw = raw.Trim();
        if (raw.Length == 0) return 0;
        if (raw == "-" || raw == "0" || raw == "-1") return 0;
        return int.TryParse(raw, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int value) && value > 0 ? value : 1;
    }

    public static int CurrentOrderId(UnitLegacy unit)
    {
        if (unit == null || unit.Removed) return 0;
        COrder order = unit.Current;
        if (order == null) return 0;
        if (order.JassOrderId != 0) return order.JassOrderId;
        return order switch
        {
            COrderTarget { IsAttackCommand: true } or COrderTarget { IsPointAttackCommand: true } => 851983,
            MovementExecution => 851986,
            CastOrder cast => JassFourCc.OrderId(cast.Ability?.OrderId),
            PlayerHarvestOrder harvest => harvest.CurrentJassOrderId,
            ConstructionWorkOrder work => JassFourCc.FourCC(work.Structure?.TypeId ?? ""),
            _ => 0,
        };
    }

    bool CanPickUpItem(UnitLegacy unit, ItemRef item) => unit?.Alive == true
        && unit.HasUsableInventory && InventoryDataFlag(unit, "DataD")
        && item is { Removed: false } && item.Owner == null
        && (!item.Powerup || InventoryGrantsItemAbilities(unit));

    internal bool CanDropItem(UnitLegacy unit, ItemRef item) => unit?.Alive == true
        && unit.HasUsableInventory && InventoryDataFlag(unit, "DataE")
        && item is { Removed: false, Droppable: true } && item.Owner == unit;

    internal bool DropItem(UnitLegacy unit, ItemRef item, Vec2 position)
    {
        if (unit == null || item?.Owner != unit || item.IsIllusionCopy) return false;
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.ItemDropped,
            Source = unit,
            Target = unit,
            ManipulatedItem = item,
        });
        return this.RemoveInventoryItemAt(unit, item, position);
    }

    List<ItemRef> PhysicalInventory(UnitLegacy unit) => new(Inventory(unit));

    readonly HashSet<UnitLegacy> _reconcilingInventories = new();

    public void ReconcileUnitInventory(UnitLegacy unit)
    {
        if (unit?.Alive != true || !War3ItemOps.HasInventory(World, unit)
            || !_reconcilingInventories.Add(unit)) return;
        try
        {
            int capacity = InventoryCapacity(unit);
            List<ItemRef> items = PhysicalInventory(unit);
            for (int slot = items.Count - 1; slot >= capacity; slot--)
            {
                ItemRef item = slot < items.Count ? items[slot] : null;
                if (item == null) continue;
                this.RemoveInventoryItemAt(unit, item, unit.Pos);
            }
        }
        finally
        {
            _reconcilingInventories.Remove(unit);
        }
    }

    public void DropDeathItems(UnitLegacy unit)
    {
        if (unit == null || unit.IsIllusion || !War3ItemOps.HasInventory(World, unit)) return;
        bool dropAll = InventoryDataFlag(unit, "DataB");
        List<ItemRef> inventory = PhysicalInventory(unit);
        for (int slot = inventory.Count - 1; slot >= 0; slot--)
        {
            ItemRef item = inventory[slot];
            if (item == null || !(dropAll || item.DropOnDeath)) continue;
            this.RemoveInventoryItemAt(unit, item, unit.Pos);
        }
    }

    public bool IssuePlayerPickupItem(UnitLegacy unit, ItemRef item, bool queued = false)
    {
        if (!CanPickUpItem(unit, item)) return false;
        var order = new PlayerPickupItemOrder(this, item, CanPickUpItem, (u,i)=>AddItem(u,i));
        if (queued) { unit.Issue(order, true); return true; }
        unit.ForceIssue(order);
        return ReferenceEquals(unit.Current, order);
    }

    /// <summary>客户端 UnitAddItem 同口径：把已有物品引用塞进背包。</summary>
    public bool UnitAddItem(UnitLegacy unit, ItemRef item)
        => unit != null && item != null && AddItem(unit, item);

    /// <summary>客户端 UnitAddItemById 同口径：就地造一件物品塞进背包，失败时清掉孤儿物品。</summary>
    public ItemRef UnitAddItemById(UnitLegacy unit, string rawcode)
    {
        if (unit == null || string.IsNullOrEmpty(rawcode)) return null;
        ItemRef item = CreateItem(JassFourCc.FourCC(rawcode), unit.Pos);
        if (item == null) return null;
        if (!AddItem(unit, item)) { RemoveItem(item); return null; }
        return item;
    }

    public bool IssuePlayerGiveItem(UnitLegacy source, ItemRef item, UnitLegacy target)
    {
        if (source == null || item == null || target == null) return false;
        if (!CanDropItem(source, item)) return false;
        if (InItemTargetRange(source, target)) return DeliverTransferredItem(source, item, target);
        if (source.IsBuilding || !source.CanMove) return false;
        source.ForceIssue(new ItemTargetDeliveryOrder(this, item, target, false));
        return true;
    }

    public bool IssuePawnInventorySlotAt(UnitLegacy unit, int slot, UnitLegacy shop)
    {
        if (unit?.Alive != true || shop == null) return false;
        List<ItemRef> items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] is not ItemRef item) return false;
        if (!CanDropItem(unit, item) || !CanReceivePawn(unit, item, shop)) return false;
        if (InPawnRange(unit, shop)) return SellInventorySlotToShop(unit, slot, shop);
        if (unit.IsBuilding || !unit.CanMove) return false;
        unit.ForceIssue(new ItemTargetDeliveryOrder(this, item, shop, true));
        return true;
    }

    bool InItemTargetRange(UnitLegacy source, UnitLegacy target)
        => Vec2.Dist(source.Pos, target.Pos)
            <= (World?.GameplayConfigOrNull?.GiveItemRange ?? 150f);

    public bool IssuePlayerDropItemPoint(UnitLegacy unit, ItemRef item, Vec2 destination,
        bool queued = false)
    {
        if (!CanDropItem(unit, item)) return false;
        var order = new PlayerDropItemPointOrder(this, DropItem, item, destination);
        if (queued) { unit.Issue(order, true); return true; }
        unit.ForceIssue(order);
        return ReferenceEquals(unit.Current, order);
    }



    



    



    

    Ability PawnAbility(UnitLegacy shop)
    {
        var abilities = shop?.Abilities.Items;
        for (int index = 0; abilities != null && index < abilities.Count; index++)
        {
            Ability ability = abilities[index];
            string code = ability.ObjectData?.GetString("code", ability.ObjectData.BaseId)
                ?? ability.Rawcode;
            if (code != null && code.Equals("Apit", StringComparison.OrdinalIgnoreCase))
                return ability;
        }
        return null;
    }

    internal bool CanReceivePawn(UnitLegacy source, ItemRef item, UnitLegacy shop) => source != shop
        && shop?.Alive == true && !shop.Removed && PawnAbility(shop) != null
        && item is { Pawnable: true } && this.PlayerAllied(shop.PlayerId, source.PlayerId);

    bool InPawnRange(UnitLegacy source, UnitLegacy shop) =>
        Vec2.Dist(source.Pos, shop.Pos) <= (World?.GameplayConfigOrNull?.PawnItemRange ?? 300f);

    internal bool CanAcceptTransferredItem(UnitLegacy source, ItemRef item, UnitLegacy target) =>
        source?.Alive == true && target?.Alive == true && source != target
        && target.HasUsableInventory && item != null && !item.Removed
        && (!item.Powerup || InventoryGrantsItemAbilities(target))
        && Inventory(target).Any(existing => existing == null);

    internal bool DeliverTransferredItem(UnitLegacy source, ItemRef item, UnitLegacy target)
    {
        if (!CanDropItem(source, item) || !CanAcceptTransferredItem(source, item, target)) return false;
        if (!DropItem(source, item, target.Pos)) return false;
        return AddItem(target, item, allowFullStackMerge: false);
    }

    public bool PawnInventorySlot(UnitLegacy unit, int slot)
    {
        if (unit?.Alive != true || unit.PlayerId is < 0 or >= 12) return false;
        List<ItemRef> items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] is not ItemRef item
            || !CanDropItem(unit, item) || !item.Pawnable) return false;
        UnitLegacy shop = null;
        float bestDistance = float.MaxValue;
        foreach (UnitLegacy candidate in World.Units)
        {
            if (!CanReceivePawn(unit, item, candidate) || !InPawnRange(unit, candidate)) continue;
            float distance = Vec2.Dist(unit.Pos, candidate.Pos);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            shop = candidate;
        }
        return shop != null && SellInventorySlotToShop(unit, slot, shop);
    }

    public bool SellInventorySlotToShop(UnitLegacy seller, int slot, UnitLegacy shop)
    {
        if (seller?.Alive != true || seller.PlayerId is < 0 or >= 12
            || shop?.Alive != true || shop.Removed
            || shop.GetAbility<ConstructionProgress>() != null) return false;
        if (!InPawnRange(seller, shop)) return false;
        List<ItemRef> inventory = Inventory(seller);
        if (slot < 0 || slot >= inventory.Count) return false;
        ItemRef item = inventory[slot];
        if (!CanDropItem(seller, item) || !CanReceivePawn(seller, item, shop)) return false;
        ItemTypeData data = GetItemRuntimeData(item);
        if (data == null) return false;
        if (EnsureConfiguredStock(shop) && War3StockOps.ItemStocks(World).TryGetValue(shop, out var stocks)
            && stocks.TryGetValue(item.TypeId, out EntityRef<StockEntry> entry))
            entry.Entity.Current = Math.Min(entry.Entity.Maximum, entry.Entity.Current + 1);
        CompleteItemPawn(seller, item, data, shop);
        return true;
    }

    void CompleteItemPawn(UnitLegacy seller, ItemRef item, ItemTypeData data, UnitLegacy shop)
    {
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.ItemPawned,
            Source = seller,
            TriggerUnit = seller,
            SellingUnit = shop ?? seller,
            BuyingUnit = seller,
            ManipulatedItem = item,
        });
        DropItem(seller, item, seller.Pos);
        float rate = World?.GameplayConfigOrNull?.PawnItemRate ?? .5f;
        int gold = CalculateItemPawnValue(item, data, rate, "goldcost");
        int lumber = CalculateItemPawnValue(item, data, rate, "lumbercost");
        RefundResources(seller.PlayerId, gold, lumber);
        ShowResource(seller, gold != 0 ? gold : lumber, gold == 0);
        RemoveItem(item);
    }

    static int CalculateItemPawnValue(ItemRef item, ItemTypeData data, float rate, string currency)
    {
        if (data == null) return 0;
        int uses = ReadItemUses(data);
        int charges = item.Charges > 0 ? item.Charges : uses;
        float fraction = uses != 0 ? charges / (float)uses : 1f;
        return (int)MathF.Floor(data.GetInt(currency, 0, 0, 0) * fraction * rate);
    }

    internal void AddItemResource(UnitLegacy unit, int state, int amount)
    {
        PlayerState player = Player(unit.PlayerId);
        int previous = player.States.GetValueOrDefault(state);
        int requested = Math.Max(0, amount);
        if (requested > 0)
        {
            this.AddResources(unit.PlayerId, state == 1 ? requested : 0,
                state == 2 ? requested : 0);
            ShowResource(unit, player.States.GetValueOrDefault(state) - previous,
                state == 2);
        }
        this.FirePlayerStateEvents(unit.PlayerId, state);
    }

    internal bool TryExecutePermanentItemAbility(UnitLegacy unit, ItemRef item,
        IEnumerable<string> abilitySequence, UnitLegacy target, Vec2 point,
        Action beforeConsume = null, bool deferCompletion = false)
    {
        foreach (string rawcode in abilitySequence)
        {
            AbilityTypeData data = ItemAbilityDefinition(item, rawcode);
            string baseCode = RuntimeAbilityNumbers.ResolveBaseCode(data);
            bool nativeAttributeMod = baseCode.Equals("AIxm", StringComparison.OrdinalIgnoreCase);
            int a = nativeAttributeMod
                ? JassNativeReal.ToIntegerUnchecked(
                    RuntimeAbilityNumbers.ReadFloat(data, "DataA", 1, 0))
                : RuntimeAbilityNumbers.ReadInt(data, "DataA", 1, 0);
            int b = nativeAttributeMod
                ? JassNativeReal.ToIntegerUnchecked(
                    RuntimeAbilityNumbers.ReadFloat(data, "DataB", 1, 0))
                : RuntimeAbilityNumbers.ReadInt(data, "DataB", 1, 0);
            int c = nativeAttributeMod
                ? JassNativeReal.ToIntegerUnchecked(
                    RuntimeAbilityNumbers.ReadFloat(data, "DataC", 1, 0))
                : RuntimeAbilityNumbers.ReadInt(data, "DataC", 1, 0);
            Hero hero = unit.GetAbility<Hero>();
            var context = new PermanentItemEffectContext(unit, hero, target, point, data, a, b, c);
            PermanentItemEffectResult result =
                this.ApplyPermanentItemEffect(baseCode.ToUpperInvariant(), context);
            if (result == PermanentItemEffectResult.Rejected) return false;
            if (result == PermanentItemEffectResult.Unmatched) continue;
            hero?.Recalculate();
            Vec2 effectPoint = target?.Pos ?? (point.X == 0 && point.Y == 0 ? unit.Pos : point);
            var presentation = new ObjectDataAbility { Owner = unit, SourceItem = item };
            presentation.BindObjectData(rawcode, data, initialLevel: 1, learnable: false);
            presentation.PlayInstantItemEffect(target ?? unit, effectPoint);
            if (!deferCompletion) CompleteItemUse(item, new EventContext
            {
                Event = GameEvent.ItemUsed,
                Source = unit,
                Target = unit,
                Point = effectPoint,
                OrderTargetUnit = target,
            }, beforeConsume);
            return true;
        }
        return false;
    }

    public static class OrdersAndItems
    {
        public static int AdjustGold(int raw, int foodUsed, War3GameplayConfig? config = null) =>
            raw <= 0 ? 0 : (config ?? War3GameplayConfig.Default).GoldAfterUpkeep(raw, foodUsed);

        
        public static bool HasRoom(int carried, int capacity, int incoming) =>
            capacity - carried >= incoming;

        public static int Overflow(int carried, int capacity, int incoming) =>
            Math.Max(0, carried + incoming - capacity);
    }

    public readonly struct HarvestSpec
    {
        public readonly int PerSwing;
        public readonly int Capacity;
        public readonly int GoldPerTrip;
        public readonly float Interval;
        public readonly float Radius;

        public HarvestSpec(int PerSwing, int Capacity, int GoldPerTrip, float Interval,
            float Radius)
        {
            this.PerSwing = PerSwing;
            this.Capacity = Capacity;
            this.GoldPerTrip = GoldPerTrip;
            this.Interval = Interval;
            this.Radius = Radius;
        }

        public int SwingsPerTrip => PerSwing <= 0 ? 0 : Math.Max(1, (Capacity + PerSwing - 1) / PerSwing);
        public float TripSeconds => SwingsPerTrip * Interval;
    }

    public static class Harvest
    {
        public static HarvestSpec Spec(int dataA, int dataB, int dataC, float dur, float area) =>
            new(Math.Max(0, dataA), Math.Max(1, dataB), Math.Max(0, dataC),
                MathF.Max(0.01f, dur), MathF.Max(0f, area));

        public static int Take(int capacity, int carried, int available)
        {
            int room = Math.Max(0, capacity - carried);
            return Math.Min(room, Math.Max(0, available));
        }

        public static int ChopAmount(int perSwing, int carried, int capacity) =>
            Math.Max(0, Math.Min(perSwing, capacity - carried));

        public static bool CanHarvestGold(bool typeCanGather, bool typeIsWorker) => typeCanGather && typeIsWorker;

        public static int RemainingTrips(int mineGold, int goldPerTrip) =>
            goldPerTrip <= 0 ? 0 : (mineGold + goldPerTrip - 1) / goldPerTrip;
    }

    void DropConfiguredItems(UnitLegacy unit)
    {
        if (unit == null || !_unitDropSets.Remove(unit, out IReadOnlyList<MapItemDropSet> sets))
            return;
        DropConfiguredItems(sets, unit.Pos);
    }

    Vec2 ScatterDropPosition(Vec2 origin)
    {
        double angle = World.Rng.NextDouble() * Math.PI * 2;
        double radius = World.Rng.NextDouble() * 30.0;
        return new Vec2(origin.X + (float)(Math.Cos(angle) * radius),
            origin.Y + (float)(Math.Sin(angle) * radius));
    }

    void DropConfiguredItems(IReadOnlyList<MapItemDropSet> sets, Vec2 position)
    {
        foreach (MapItemDropSet set in sets ?? Array.Empty<MapItemDropSet>())
        {
            int roll = World.Rng.Next(100);
            int cumulative = 0;
            foreach (MapItemDrop candidate in set.Items)
            {
                cumulative += Math.Clamp(candidate.Chance, 0, 100);
                if (roll >= cumulative) continue;
                int itemType = ResolvePlacedRandomItem(candidate.TypeId);
                if (itemType != 0) CreateItem(itemType, ScatterDropPosition(position));
                break;
            }
        }
    }

    void DropBalanceItems(UnitLegacy unit)
    {
        if (unit == null || unit.IsIllusion) return;
        UnitTypeData data = Objects?.Get(unit.TypeId);
        if (data == null) return;
        string drop = data.GetString("drop", "");
        if (string.IsNullOrWhiteSpace(drop)) return;
        foreach (string entry in drop.Split(',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string itemId = entry;
            float chance = 100f;
            int sep = entry.IndexOf(':');
            if (sep < 0) sep = entry.IndexOf('*');
            if (sep >= 0)
            {
                itemId = entry[..sep];
                float.TryParse(entry[(sep + 1)..], out chance);
            }
            if (string.IsNullOrWhiteSpace(itemId) || itemId == "_") continue;
            if (World.Rng.NextDouble() * 100f < chance)
            {
                int itemType = ResolvePlacedRandomItem(itemId);
                if (itemType != 0) CreateItem(itemType, unit.Pos);
            }
        }
    }

    int ResolvePlacedRandomItem(string rawcode)
    {
        if (rawcode?.Length != 4 || rawcode.All(c => c == '\0')) return 0;
        if (rawcode[0] == 'Y' && rawcode[2] == 'I'
            && rawcode[1] is >= 'i' and <= 'p'
            && rawcode[3] is >= '0' and <= '9')
            return ChooseRandomItemType(rawcode[1] - 'i', rawcode[3] - '0');
        return JassFourCc.FourCC(rawcode);
    }

    int ChooseRandomItemType(int type, int level)
    {
        ItemTypeData[] candidates = (Objects?.Items ?? Array.Empty<ItemTypeData>())
            .Where(item => (level == -1 || item.GetInt(type == 7 ? "oldLevel" : "Level", 0, 0, 0) == level)
                && (type is 7 or 8 || JassFourCc.ItemTypeId(item.GetString("class", "")) == type)
                && item.GetInt("pickRandom", 0, 0, 0) != 0)
            .OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
        return candidates.Length == 0 ? 0 : JassFourCc.FourCC(candidates[World.Rng.Next(candidates.Length)].Id);
    }
}
