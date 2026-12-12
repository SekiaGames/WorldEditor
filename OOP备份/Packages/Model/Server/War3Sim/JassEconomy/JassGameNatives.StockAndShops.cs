using System;
using System.Collections.Generic;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly HashSet<int> _removedItemTypesFromAllStock = new();
    readonly HashSet<int> _globallyRemovedUnits = new();
    readonly Queue<(int PlayerId, string Reason)> _stockPurchaseNotices = new();

    public void SetUnitTypeSlots(UnitLegacy shop, int slots)
    {
        if (shop != null) War3StockOps.UnitTypeSlots(World)[shop] = Math.Clamp(slots, 0, 12);
    }

    public void SetItemTypeSlots(UnitLegacy shop, int slots)
    {
        if (shop != null) War3StockOps.ItemTypeSlots(World)[shop] = Math.Clamp(slots, 0, 12);
    }

    public void SetAllUnitTypeSlots(int slots) =>
        War3StockOps.SetAllUnitTypeSlots(World, Math.Clamp(slots, 0, 12));

    public void SetAllItemTypeSlots(int slots) =>
        War3StockOps.SetAllItemTypeSlots(World, Math.Clamp(slots, 0, 12));

    public bool TryDequeueStockPurchaseNotice(out int playerId, out string reason)
    {
        if (_stockPurchaseNotices.TryDequeue(out var notice))
        {
            playerId = notice.PlayerId;
            reason = notice.Reason;
            return true;
        }
        playerId = -1;
        reason = null;
        return false;
    }

    public IReadOnlyList<StockItemView> GetStockView(UnitLegacy shop, int buyerPlayerId)
    {
        if (!CanTradeWith(shop, buyerPlayerId)) return Array.Empty<StockItemView>();
        return GetStockView(shop);
    }

    IReadOnlyList<StockItemView> GetStockView(UnitLegacy shop)
    {
        if (shop == null || shop.GetAbility<ConstructionProgress>() != null)
            return Array.Empty<StockItemView>();
        EnsureConfiguredStock(shop);
        var result = new List<StockItemView>();
        int unitSlots = War3StockOps.UnitTypeSlots(World).GetValueOrDefault(shop,
            War3StockOps.AllUnitTypeSlots(World));
        int itemSlots = War3StockOps.ItemTypeSlots(World).GetValueOrDefault(shop,
            War3StockOps.AllItemTypeSlots(World));
        if (War3StockOps.UnitStocks(World).TryGetValue(shop, out var units))
            foreach (EntityRef<StockEntry> reference in units.Values.Take(unitSlots))
            {
                StockEntry entry = reference.Entity;
                result.Add(new StockItemView(entry.TypeId, true, entry.Current,
                    entry.Maximum, entry.Restock, entry.RestockTotal));
            }
        if (War3StockOps.ItemStocks(World).TryGetValue(shop, out var items))
            foreach (EntityRef<StockEntry> reference in VisibleItemStock(items, itemSlots))
            {
                StockEntry entry = reference.Entity;
                result.Add(new StockItemView(entry.TypeId, false, entry.Current,
                    entry.Maximum, entry.Restock, entry.RestockTotal));
            }
        return result;
    }

    static IEnumerable<EntityRef<StockEntry>> VisibleItemStock(
        Dictionary<int, EntityRef<StockEntry>> items, int dynamicSlots)
    {
        int dynamicIndex = 0;
        foreach (EntityRef<StockEntry> entry in items.Values)
            if (entry.Entity.Configured || dynamicIndex++ < dynamicSlots) yield return entry;
    }

    internal bool CanTradeWith(UnitLegacy shop, int buyerPlayerId)
    {
        if (shop == null) return false;
        if (shop.PlayerId == buyerPlayerId || shop.PlayerId is >= 12 and <= 15) return true;
        return this.PlayerAllied(buyerPlayerId, shop.PlayerId)
            && this.PlayerAllied(shop.PlayerId, buyerPlayerId);
    }

    War3TypeData StockData(int typeId, bool isUnit)
    {
        string rawcode = this.Rawcode(typeId);
        return isUnit ? Objects?.Get(rawcode) : Objects?.GetItem(rawcode);
    }

    float ResolveStockRegen(int typeId, bool isUnit, float overrideRestock = -1f)
    {
        if (overrideRestock >= 0) return overrideRestock;
        War3TypeData data = StockData(typeId, isUnit);
        if (data == null) return 0;
        if (data.Fields.ContainsKey("stockRegen"))
            return Math.Max(0, data.GetFloat("stockRegen", 0, 0, 0));
        return Math.Max(0, data.GetFloat("stockReplenishInterval", 0, 0, 0));
    }

    public bool EnsureConfiguredStock(UnitLegacy shop)
    {
        if (shop?.Alive != true || shop.Removed
            || shop.GetAbility<ConstructionProgress>() != null) return false;
        UnitTypeData data = Objects?.Get(shop.TypeId);
        if (data == null) return true;
        AddConfiguredStock(War3StockOps.UnitStocks(World), shop, data.GetString("Sellunits", ""));
        AddConfiguredItemStock(shop, data.GetString("Makeitems", ""));
        AddConfiguredItemStock(shop, data.GetString("Sellitems", ""));
        if (shop.TypeId.Equals("ovln", StringComparison.OrdinalIgnoreCase))
            AddConfiguredItemStock(shop, "hslv,plcl");
        return true;
    }

    void AddConfiguredItemStock(UnitLegacy shop, string configured) =>
        AddConfiguredStock(War3StockOps.ItemStocks(World), shop, configured);

    void AddConfiguredStock(
        Dictionary<UnitLegacy, Dictionary<int, EntityRef<StockEntry>>> stocks,
        UnitLegacy shop, string configured)
    {
        if (string.IsNullOrWhiteSpace(configured)) return;
        if (!stocks.TryGetValue(shop, out var entries)) stocks[shop] = entries = new();
        bool isUnit = ReferenceEquals(stocks, War3StockOps.UnitStocks(World));
        foreach (string value in configured.Split(new[] { ',', ';' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (value.Length < 4) continue;
            int typeId = JassFourCc.FourCC(value[..4]);
            if (entries.ContainsKey(typeId)
                || !isUnit && _removedItemTypesFromAllStock.Contains(typeId)
                || isUnit && _globallyRemovedUnits.Contains(typeId)) continue;
            War3TypeData data = StockData(typeId, isUnit);
            int maximum = Math.Max(1, data?.GetInt("stockMax", 0, 0, 1) ?? 1);
            float start = Math.Max(0, data?.GetFloat("stockStart", 0, 0, 0) ?? 0);
            float regen = ResolveStockRegen(typeId, isUnit);
            int current;
            float remaining, total;
            if (start <= 0)
            {
                current = maximum;
                remaining = total = 0;
            }
            else if ((World?.Now ?? 0) < start)
            {
                current = 0;
                remaining = start - (World?.Now ?? 0);
                total = start;
            }
            else
            {
                float elapsed = (World?.Now ?? 0) - start;
                current = regen > 0 ? Math.Min(maximum, 1 + (int)(elapsed / regen)) : maximum;
                remaining = current < maximum ? regen - elapsed % regen : 0;
                total = remaining > 0 ? regen : 0;
            }
            StockEntry stock = War3StockOps.Create(World);
            stock.TypeId = typeId;
            stock.Current = current;
            stock.Maximum = maximum;
            stock.Restock = remaining;
            stock.RestockTotal = total;
            stock.Configured = true;
            entries[typeId] = stock;
        }
    }

    StockEntry ConsumeStock(StockEntry stock, bool isUnit)
    {
        if (ResolveStockRegen(stock.TypeId, isUnit) <= 0)
        {
            stock.Current = stock.Maximum;
            stock.Restock = stock.RestockTotal = 0;
            return stock;
        }
        int remaining = stock.Current - 1;
        if (remaining < stock.Maximum && stock.Restock <= 0)
        {
            float regen = ResolveStockRegen(stock.TypeId, isUnit);
            stock.Current = remaining;
            stock.Restock = regen;
            stock.RestockTotal = regen;
            return stock;
        }
        stock.Current = remaining;
        return stock;
    }

    static Ability PurchaseSelectionAbility(UnitLegacy shop)
    {
        var abilities = shop?.Abilities.Items;
        for (int index = 0; abilities != null && index < abilities.Count; index++)
        {
            Ability ability = abilities[index];
            string code = RuntimeAbilityNumbers.ResolveBaseCode(ability.ObjectData);
            if (code.Equals("Aneu", StringComparison.OrdinalIgnoreCase)
                || code.Equals("Aall", StringComparison.OrdinalIgnoreCase)) return ability;
        }
        return null;
    }

    public float PurchaseSelectionRange(UnitLegacy shop)
    {
        Ability ability = PurchaseSelectionAbility(shop);
        return ability == null ? 600f
            : RuntimeAbilityNumbers.ReadFloat(ability.ObjectData, "DataA", 1, 0f);
    }

    bool IsItemIdPowerup(int typeId) =>
        (Objects?.GetItem(this.Rawcode(typeId))?.GetInt("powerup", 0, 0, 0) ?? 0) != 0;

    bool CanReceiveStock(int buyerId, UnitLegacy unit) => unit != null
        && (unit.PlayerId == buyerId
            || (this.PlayerAllied(buyerId, unit.PlayerId) && this.PlayerAllied(unit.PlayerId, buyerId)
                && this.PlayerAlliance(unit.PlayerId, buyerId, 6)));

    bool HasStockItemRoom(UnitLegacy unit, int typeId)
    {
        foreach (ItemRef existing in Inventory(unit))
            if (existing == null || existing.TypeId == typeId && existing.Charges > 0) return true;
        return false;
    }

    UnitLegacy FindItemBuyer(int buyerId, UnitLegacy shop, int typeId, UnitLegacy receiver = null)
    {
        UnitLegacy best = null;
        float bestDistance = float.MaxValue;
        int bestPriority = int.MaxValue;
        bool neutralSelection = PurchaseSelectionAbility(shop) != null;
        bool powerup = IsItemIdPowerup(typeId);
        float range = PurchaseSelectionRange(shop);
        foreach (UnitLegacy unit in World.Units)
        {
            if (receiver != null && !ReferenceEquals(unit, receiver)) continue;
            if (unit == null || !unit.Alive || unit.Removed || !unit.HasUsableInventory) continue;
            if (!CanReceiveStock(buyerId, unit)) continue;
            float distance = Vec2.Dist(unit.Pos, shop.Pos);
            if (distance > range) continue;
            int priority = neutralSelection
                ? (unit.PlayerId == buyerId ? 0 : 2) + (unit.IsHero && !unit.IsIllusion ? 0 : 1)
                : 0;
            if (priority > bestPriority || priority == bestPriority && distance >= bestDistance) continue;
            if (!(powerup && InventoryGrantsItemAbilities(unit)) && !HasStockItemRoom(unit, typeId))
                continue;
            best = unit;
            bestDistance = distance;
            bestPriority = priority;
        }
        return best;
    }

    bool IsInventoryFullWithNoStockRoom(int buyerId, UnitLegacy shop, int typeId)
    {
        if (shop == null) return false;
        bool powerup = IsItemIdPowerup(typeId);
        float range = PurchaseSelectionRange(shop);
        foreach (UnitLegacy unit in World.Units)
        {
            if (unit == null || !unit.Alive || unit.Removed || !unit.HasUsableInventory) continue;
            if (!CanReceiveStock(buyerId, unit)) continue;
            if (Vec2.Dist(unit.Pos, shop.Pos) > range) continue;
            if (powerup && InventoryGrantsItemAbilities(unit)) continue;
            if (!HasStockItemRoom(unit, typeId)) return true;
        }
        return false;
    }

    UnitLegacy FindUnitStockBuyer(int buyerId, UnitLegacy shop)
    {
        float bestDistance = PurchaseSelectionRange(shop);
        UnitLegacy best = null;
        foreach (UnitLegacy unit in World.Units)
        {
            if (unit == null || ReferenceEquals(unit, shop) || !unit.Alive || unit.Removed
                || unit.Hidden) continue;
            if (!CanReceiveStock(buyerId, unit)) continue;
            float distance = Vec2.Dist(unit.Pos, shop.Pos);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = unit;
        }
        return best;
    }

    int CountPlayerHeroes(int playerId, string rawcode, bool sameType)
    {
        int count = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (unit == null || unit.Removed || !unit.Alive || unit.PlayerId != playerId
                || !unit.IsHero || unit.IsIllusion) continue;
            if (sameType
                && !string.Equals(unit.TypeId, rawcode, StringComparison.OrdinalIgnoreCase)) continue;
            count++;
        }
        return count;
    }

    public bool PurchaseUnit(int buyerPlayerId, UnitLegacy shop, string rawcode,
        out string failureReason)
    {
        failureReason = "";
        if (shop?.Alive != true || shop.Removed
            || shop.GetAbility<ConstructionProgress>() != null) return false;
        if (!CanTradeWith(shop, buyerPlayerId))
        {
            failureReason = "cannot-trade";
            return false;
        }
        if (!EnsureConfiguredStock(shop)) return false;
        int typeId = JassFourCc.FourCC(rawcode);
        if (!War3StockOps.UnitStocks(World).TryGetValue(shop, out var units)
            || !units.TryGetValue(typeId, out EntityRef<StockEntry> stockRef)
            || stockRef.Entity.Current <= 0)
        {
            failureReason = "no-stock";
            return false;
        }
        if (PurchaseSelectionAbility(shop) != null && FindUnitStockBuyer(buyerPlayerId, shop) == null)
        {
            failureReason = "no-nearby-buyer";
            return false;
        }
        UnitTypeData data = Objects?.Get(rawcode);
        if (data == null) return false;
        if (!MeetsStockRequirements(Player(buyerPlayerId), data))
        {
            failureReason = "requirements";
            return false;
        }
        if (IsHeroUnitId(typeId))
        {
            if (CountPlayerHeroes(buyerPlayerId, rawcode, false) >= 3)
            {
                failureReason = "hero-limit";
                return false;
            }
            if (CountPlayerHeroes(buyerPlayerId, rawcode, true) >= 1)
            {
                failureReason = "hero-type-limit";
                return false;
            }
        }
        int food = this.UnitFoodUsed(rawcode);
        if (food > 0 && this.CurrentFoodUsed(buyerPlayerId) + food > this.CurrentFoodCap(buyerPlayerId))
        {
            failureReason = "food";
            return false;
        }
        int gold = Math.Max(0, data.GetInt("goldcost", 0, 0, 0));
        int lumber = Math.Max(0, data.GetInt("lumbercost", 0, 0, 0));
        if (!TrySpendResources(buyerPlayerId, gold, lumber))
        {
            failureReason = "no-resources";
            return false;
        }
        UnitLegacy sold = TrySpawnSoldUnit(buyerPlayerId, rawcode, shop);
        if (sold == null)
        {
            RefundResources(buyerPlayerId, gold, lumber);
            failureReason = "spawn-failed";
            return false;
        }
        ConsumeStock(stockRef.Entity, true);
        units[typeId] = stockRef;
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.UnitSold,
            Source = shop,
            Target = sold,
            TriggerUnit = shop,
            TriggerPlayerId = shop.PlayerId,
            SellingUnit = shop,
            BuyingUnit = sold,
            SoldUnit = sold,
        });
        return true;
    }

    public bool PurchaseStock(int buyerPlayerId, UnitLegacy shop, int typeId, out string failureReason,
        UnitLegacy receiver = null)
    {
        failureReason = "";
        if (shop?.Alive != true || shop.Removed
            || shop.GetAbility<ConstructionProgress>() != null) return false;
        if (!CanTradeWith(shop, buyerPlayerId))
        {
            failureReason = "cannot-trade";
            return false;
        }
        if (!EnsureConfiguredStock(shop)) return false;
        if (!War3StockOps.ItemStocks(World).TryGetValue(shop, out var items)
            || !items.TryGetValue(typeId, out EntityRef<StockEntry> stock) || stock.Entity.Current <= 0)
            return false;
        UnitLegacy buyingUnit = FindItemBuyer(buyerPlayerId, shop, typeId, receiver);
        if (buyingUnit == null)
        {
            failureReason = IsInventoryFullWithNoStockRoom(buyerPlayerId, shop, typeId)
                ? "inventory-full" : "no-receiver";
            return false;
        }
        ItemTypeData data = Objects?.GetItem(this.Rawcode(typeId));
        if (data == null) return false;
        if (!MeetsStockRequirements(Player(buyerPlayerId), data))
        {
            failureReason = "requirements";
            return false;
        }
        int gold = Math.Max(0, data.GetInt("goldcost", 0, 0, 0));
        int lumber = Math.Max(0, data.GetInt("lumbercost", 0, 0, 0));
        if (!TrySpendResources(buyerPlayerId, gold, lumber))
        {
            failureReason = "no-resources";
            return false;
        }
        ItemRef item = CreateItem(typeId, shop.Pos);
        if (item == null || !AddItem(buyingUnit, item))
        {
            if (item != null) RemoveItem(item);
            RefundResources(buyerPlayerId, gold, lumber);
            failureReason = "delivery-failed";
            return false;
        }
        ConsumeStock(stock.Entity, false);
        items[typeId] = stock;
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.ItemSold,
            Source = shop,
            Target = shop,
            TriggerUnit = shop,
            TriggerPlayerId = shop.PlayerId,
            SellingUnit = shop,
            BuyingUnit = buyingUnit,
            SoldItem = item,
        });
        return true;
    }

    void StepConfiguredItemStocks(float deltaTime)
    {
        if (deltaTime <= 0) return;
        StepStocks(War3StockOps.ItemStocks(World), false, deltaTime);
        StepStocks(War3StockOps.UnitStocks(World), true, deltaTime);
    }

    void StepStocks(Dictionary<UnitLegacy, Dictionary<int, EntityRef<StockEntry>>> stocks,
        bool isUnit, float deltaTime)
    {
        foreach ((UnitLegacy shop, Dictionary<int, EntityRef<StockEntry>> entries) in stocks)
        {
            if (shop.Removed || !shop.Alive
                || shop.GetAbility<ConstructionProgress>() != null) continue;
            foreach (EntityRef<StockEntry> reference in entries.Values)
            {
                StockEntry stock = reference.Entity;
                if (stock.Current >= stock.Maximum || stock.Restock <= 0) continue;
                float remaining = stock.Restock - deltaTime;
                int current = stock.Current;
                float total = stock.RestockTotal;
                if (remaining <= 0)
                {
                    float regen = ResolveStockRegen(stock.TypeId, isUnit);
                    current++;
                    if (regen <= 0) current = stock.Maximum;
                    if (regen > 0 && current < stock.Maximum)
                    {
                        int extra = Math.Min(stock.Maximum - current,
                            (int)Math.Floor(-remaining / regen));
                        current += extra;
                        remaining += (extra + 1) * regen;
                    }
                    total = regen;
                    if (current >= stock.Maximum) remaining = total = 0;
                }
                stock.Current = current;
                stock.Restock = remaining;
                stock.RestockTotal = total;
            }
        }
    }

    public bool CanEverMeetPlayerRequirements(int playerId, War3TypeData data)
    {
        PlayerState buyer = Player(playerId);
        string[] requirements = SplitObjectList(data?.GetString("Requires", ""));
        string[] amounts = SplitObjectList(data?.GetString("Requiresamount", ""));
        for (int i = 0; i < requirements.Length; i++)
        {
            int amount = i < amounts.Length && int.TryParse(amounts[i], out int parsed)
                ? Math.Max(1, parsed) : 1;
            if (this.MeetsRequirement(buyer, requirements[i], amount)) continue;
            int maximum = buyer.TechMaxAllowed.GetValueOrDefault(JassFourCc.FourCC(requirements[i]), -1);
            if (maximum >= 0 && maximum < amount) return false;
        }
        return true;
    }

    public bool MeetsStockRequirements(PlayerState buyer, War3TypeData data)
    {
        string[] requirements = SplitObjectList(data?.GetString("Requires", ""));
        if (requirements.Length == 0)
            requirements = data?.Id.ToLowerInvariant() switch
            {
                "ofir" => new[] { "hcas" },
                "oli2" => new[] { "ofrt" },
                "ocor" => new[] { "unp2" },
                "oven" => new[] { "etoe" },
                _ => requirements,
            };
        if (requirements.Length == 0) return true;
        string[] amounts = SplitObjectList(data.GetString("Requiresamount", ""));
        for (int index = 0; index < requirements.Length; index++)
        {
            int amount = index < amounts.Length && int.TryParse(amounts[index], out int parsed)
                ? Math.Max(1, parsed) : 1;
            if (!this.MeetsRequirement(buyer, requirements[index], amount)) return false;
        }
        return true;
    }
}