using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;


[EnableClass]
public sealed partial class JassGameNatives
{
    const int DefaultInventorySlots = 6;

    internal float ClockScale = 1f;
    internal EntityRef<TimerRef> ExpiredTimer;
    bool _forceCinematicSubtitles;
    internal bool ForceCinematicSubtitlesValue
    {
        get => _forceCinematicSubtitles;
        set => _forceCinematicSubtitles = value;
    }

    internal readonly HashSet<int> InfiniteManaCheatPlayers = new();
    internal readonly Dictionary<int, float> CheatConstructionSpeedMultipliers = new();
    internal readonly Dictionary<(int Player, int Resource), int> PillageResourceTenths = new();

    readonly Dictionary<UnitLegacy, IReadOnlyList<MapItemDropSet>> _unitDropSets = new();
    internal readonly Dictionary<int, int> GoldLostToUpkeep = new();
    internal readonly Dictionary<string, string> LocalizedStrings = new(StringComparer.Ordinal);
    internal readonly Dictionary<int, string> RawcodeCache = new();
    internal string[] HeroDeathFormats;
    internal readonly Dictionary<(int Player, int State), int> ObservedPlayerFoodEvents = new();
    internal readonly Dictionary<int, int> ObservedFoodSupplyByPlayer = new();
    internal readonly Dictionary<int, int> ScriptFoodUsedOffsets = new();
    internal TerrainGrid TreeBlightTerrain;
    internal TerrainGrid TreeBlightEventTerrain;
    internal int TreeBlightVersion = -1;
    internal readonly List<int> BlightTreeCandidates = new();
    internal double TimeOfDayScale = 1.0;
    internal bool TimeOfDaySuspended;

    public ItemRef ItemRefById(int id) =>
        id >= 0 ? War3ItemOps.Find(World, id) : null;

    public ItemTypeData GetItemRuntimeData(ItemRef item) => item?.RuntimeData ?? (item == null
        ? null : Objects?.GetItem(this.Rawcode(item.TypeId)));

    public AbilityTypeData ItemAbilityDefinition(ItemRef item, string id) =>
        Objects?.GetAbility(id);

    internal Ability CreateInventoryItemAbility(string rawcode, AbilityTypeData data)
    {
        if (data == null) return null;
        var generic = new ObjectDataAbility();
        generic.BindObjectData(rawcode, data, initialLevel: 1, learnable: false);
        return RuntimeAbilityFactory.Specialize(generic, data, Objects, false);
    }

    public int InventoryCapacity(UnitLegacy unit)
    {
        if (unit == null) return 0;
        var abilities = unit.Abilities.Items;
        for (int i = 0; i < abilities.Count; i++)
        {
            Ability ability = abilities[i];
            if (ability.IsDisabledExcept(AbilityDisableType.Cargo | AbilityDisableType.Illusion
                | AbilityDisableType.Channel)) continue;
            string code = (ability.ObjectData?.GetString("code", ability.ObjectData.BaseId)
                ?? ability.Rawcode)?.Trim();
            if (!string.Equals(code, "AInv", StringComparison.OrdinalIgnoreCase)) continue;
            float value = RuntimeAbilityNumbers.ReadFloat(ability.ObjectData, "DataA",
                Math.Max(1, ability.Level), 0);
            return Math.Clamp((int)value, 0, DefaultInventorySlots);
        }
        return 0;
    }

    public List<ItemRef> Inventory(UnitLegacy unit)
    {
        if (unit == null) return new List<ItemRef>();
        int capacity = InventoryCapacity(unit);
        War3ItemOps.Trim(World, unit, capacity);
        return War3ItemOps.Inventory(World, unit);
    }

    internal void BeginItemCooldown(ItemRef item, Ability ability)
    {
        if (item == null || ability == null || ability.Cooldown <= 0) return;
        item.CooldownTotal = ability.Cooldown;
        item.CooldownReadyTick = (World?.Tick ?? 0)
            + (int)Math.Ceiling(ability.Cooldown / Math.Max(0.01f, ET.OpenWC3.World.TickSeconds));
    }

    public float ItemCooldownRemaining(ItemRef item) => item == null ? 0f
        : Math.Max(0f, (item.CooldownReadyTick - (World?.Tick ?? 0))
            * ET.OpenWC3.World.TickSeconds);

    public float ItemCooldownRatio(ItemRef item)
    {
        float total = item?.CooldownTotal ?? 0f;
        return total <= 0f ? 0f : Math.Clamp(ItemCooldownRemaining(item) / total, 0f, 1f);
    }

    internal void CompleteItemUse(ItemRef item, EventContext context, Action beforeConsume = null) =>
        ConsumeItemCharge(item, beforeConsume, context);

    void ConsumeItemCharge(ItemRef item, Action beforeConsume = null,
        EventContext context = null)
    {
        beforeConsume?.Invoke();
        if (item == null || item.Removed) return;
        if (item.Powerup)
        {
            RemoveConsumedItem(item);
            return;
        }
        item.CarrierFirst = item.CarrierSecond = item.Owner == null ? -1 : 0;
        NativeItemCharges.Consume(item,
            () => item.Owner is { Removed: false } carrier ? carrier : null,
            _ => { if (context != null) NotifyItemUsed(item, context); },
            (_, _) => item.Life = 0,
            () => { if (!item.Removed) RemoveConsumedItem(item); },
            () => { });
    }

    void NotifyItemUsed(ItemRef item, EventContext context)
    {
        UnitLegacy carrier = item?.Owner;
        if (carrier == null || carrier.Removed) return;
        EventContext used = context ?? new EventContext
        {
            Event = GameEvent.ItemUsed,
            Source = carrier,
            Target = carrier,
            Point = carrier.Pos,
        };
        used.ManipulatedItem = item;
        used.TriggerUnit = carrier;
        used.TriggerPlayerId = carrier.PlayerId;
        EventBus.FireScoped(World, used, EventSubscriptionScope.PlayerUnit);
        var unitContext = used.Snapshot();
        unitContext.TriggerPlayerId = -1;
        EventBus.FireScoped(World, unitContext, EventSubscriptionScope.UnitLegacy);
        EventBus.FireScoped(World, unitContext.Snapshot(), EventSubscriptionScope.Any);
    }

    void RemoveConsumedItem(ItemRef item)
    {
        War3ItemOps.MarkConsuming(World, item);
        try { RemoveItemEntity(item); }
        finally { War3ItemOps.UnmarkConsuming(World, item); }
    }

    internal static bool ItemAbilityTargetsItems(AbilityTypeData data) => data != null
        && RuntimeAbilityNumbers.ReadTargetRules(data, 1)
            .Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Any(value => value.Equals("item", StringComparison.OrdinalIgnoreCase));

    internal bool TryResolveItemBuildRawcode(UnitLegacy owner, AbilityTypeData ability, out string rawcode)
    {
        rawcode = null;
        string baseCode = RuntimeAbilityNumbers.ResolveBaseCode(ability);
        if (baseCode.ToUpperInvariant() is not ("AIBL" or "AIBG" or "AIBT"
            or "AIBB" or "AIBF" or "AIBR" or "AIBS" or "AIBH")) return false;
        string[] candidates =
        {
            RuntimeAbilityNumbers.ReadString(ability, "UnitID", 1),
            RuntimeAbilityNumbers.ReadString(ability, "DataA", 1),
        };
        foreach (string candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate) || candidate == "_") continue;
            rawcode = candidate.Length >= 4 ? candidate[..4] : candidate;
            return true;
        }
        return false;
    }

    string ResolveInventoryItemActiveAbility(ItemTypeData itemData) =>
        RuntimeItemAbilityResolution.ResolveActiveAbility(Objects, itemData);

    public bool UseInventorySlot(UnitLegacy unit, int slot)
    {
        if (unit == null) return false;
        List<ItemRef> items = Inventory(unit);
        return slot >= 0 && slot < items.Count && items[slot] != null
            && this.UseItem(unit, items[slot]);
    }

    public float InventoryItemCooldownRemaining(UnitLegacy unit, int slot)
    {
        if (unit == null) return 0f;
        List<ItemRef> items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] == null) return 0f;
        return ItemCooldownRemaining(items[slot]);
    }

    public bool InventoryItemRequiresUnitTarget(UnitLegacy unit, int slot)
    {
        if (unit == null) return false;
        List<ItemRef> items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] == null) return false;
        ItemTypeData data = GetItemRuntimeData(items[slot]);
        string active = ResolveInventoryItemActiveAbility(data);
        if (active == null) return false;
        AbilityTypeData ability = ItemAbilityDefinition(items[slot], active);
        string baseCode = RuntimeAbilityNumbers.ResolveBaseCode(ability);
        if (active.Equals("AItp", StringComparison.OrdinalIgnoreCase)
            || baseCode.Equals("AItp", StringComparison.OrdinalIgnoreCase)) return true;
        Ability runtime = CreateInventoryItemAbility(active, ability);
        return runtime?.TargetMode is AbilityTargetMode.Unit or AbilityTargetMode.UnitOrPoint;
    }

    public bool InventoryItemRequiresItemTarget(UnitLegacy unit, int slot)
    {
        if (unit == null) return false;
        var items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] == null) return false;
        string active = ResolveInventoryItemActiveAbility(GetItemRuntimeData(items[slot]));
        return active != null && ItemAbilityTargetsItems(ItemAbilityDefinition(items[slot], active));
    }

    public bool InventoryItemRequiresPointTarget(UnitLegacy unit, int slot)
    {
        if (unit == null) return false;
        List<ItemRef> items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] == null) return false;
        ItemTypeData data = GetItemRuntimeData(items[slot]);
        string active = ResolveInventoryItemActiveAbility(data);
        if (active == null) return false;
        AbilityTypeData ability = ItemAbilityDefinition(items[slot], active);
        if (TryResolveItemBuildRawcode(unit, ability, out _)) return true;
        Ability runtime = CreateInventoryItemAbility(active, ability);
        return runtime?.TargetMode is AbilityTargetMode.Point or AbilityTargetMode.UnitOrPoint;
    }

    public bool InventoryItemRequiresBuildingTarget(UnitLegacy unit, int slot)
    {
        if (unit == null) return false;
        List<ItemRef> items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] == null) return false;
        ItemTypeData data = GetItemRuntimeData(items[slot]);
        string active = ResolveInventoryItemActiveAbility(data);
        if (active == null) return false;
        AbilityTypeData ability = ItemAbilityDefinition(items[slot], active);
        string baseCode = RuntimeAbilityNumbers.ResolveBaseCode(ability);
        return active.Equals("AItp", StringComparison.OrdinalIgnoreCase)
            || baseCode.Equals("AItp", StringComparison.OrdinalIgnoreCase);
    }

    public bool UseInventorySlotTarget(UnitLegacy unit, int slot, UnitLegacy target)
    {
        if (unit == null) return false;
        List<ItemRef> items = Inventory(unit);
        return slot >= 0 && slot < items.Count && items[slot] != null
            && this.UseItem(unit, items[slot], target?.Pos ?? default, targetUnit: target);
    }

    public bool UseInventorySlotPoint(UnitLegacy unit, int slot, Vec2 point)
    {
        if (unit == null) return false;
        List<ItemRef> items = Inventory(unit);
        return slot >= 0 && slot < items.Count && items[slot] != null
            && this.UseItem(unit, items[slot], point);
    }

    public bool UseInventorySlotItemTarget(UnitLegacy unit, int slot, ItemRef target)
    {
        if (unit == null || target == null) return false;
        var items = Inventory(unit);
        return slot >= 0 && slot < items.Count && items[slot] != null
            && this.UseItem(unit, items[slot], targetItem: target);
    }

    public bool UseInventorySlotHome(UnitLegacy hero, int slot)
    {
        if (hero?.Alive != true || hero.Removed
            || !InventoryItemRequiresBuildingTarget(hero, slot)) return false;
        UnitLegacy townHall = null;
        float bestDistance = float.MaxValue;
        foreach (UnitLegacy unit in World.Units)
        {
            if (unit == null || !unit.Alive || unit.Removed || !unit.IsBuilding) continue;
            if (unit.PlayerId != hero.PlayerId) continue;
            if (!unit.Identity.Is(Classification.TownHall)) continue;
            if (unit.GetAbility<ConstructionProgress>() != null) continue;
            float distance = Vec2.Dist(unit.Pos, hero.Pos);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            townHall = unit;
        }
        return townHall != null && UseInventorySlotTarget(hero, slot, townHall);
    }

    public bool TryGetInventoryItemBuildRawcode(UnitLegacy unit, int slot, out string rawcode)
    {
        rawcode = null;
        if (unit == null) return false;
        List<ItemRef> items = Inventory(unit);
        if (slot < 0 || slot >= items.Count || items[slot] == null) return false;
        ItemTypeData itemData = GetItemRuntimeData(items[slot]);
        foreach (string abilityId in SplitObjectList(itemData?.GetString("abilList", "")))
            if (TryResolveItemBuildRawcode(unit, ItemAbilityDefinition(items[slot], abilityId),
                out rawcode)) return true;
        return false;
    }

    internal static string[] SplitObjectList(string value) => string.IsNullOrEmpty(value)
        ? Array.Empty<string>()
        : value.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries
            | StringSplitOptions.TrimEntries);

    public bool TrySpendResources(int playerId, int gold, int lumber)
    {
        if (!CanSpendResources(playerId, gold, lumber, out _)) return false;
        this.AddResources(playerId, -gold, -lumber);
        return true;
    }

    internal bool CanSpendResources(int playerId, int gold, int lumber, out string error)
    {
        error = null;
        PlayerState current = Player(playerId);
        if (current.Gold < gold)
        {
            error = "金币不足。";
            return false;
        }
        if (current.Lumber < lumber)
        {
            error = "木材不足。";
            return false;
        }
        return true;
    }

    public void RefundResources(int playerId, int gold, int lumber)
    {
        this.AddResources(playerId, gold, lumber);
    }

    int _localPlayerId;
    bool _localPlayerAssignedByMap;

    public int LocalPlayerId => _localPlayerId;
    public int TrackedInventoryOwners => War3ItemOps.InventoryOwnerCount(World);

    public int GetPlayerTeam(int playerId) => Player(playerId).Team;
    public int GetPlayerColor(int playerId) => Player(playerId).Color;
    public int GetPlayerController(int playerId) => Player(playerId).Controller;
    public int GetPlayerSlotState(int playerId) => Player(playerId).SlotState;
    public int GetPlayerRacePreference(int playerId) => Player(playerId).RacePreference;
    public string GetPlayerName(int playerId) => this.ReadPlayerName(Player(playerId));

    public void SetPlayerTeam(int playerId, int team) => Player(playerId).Team = team;
    public void SetPlayerColor(int playerId, int color) => Player(playerId).Color = color;
    public void SetPlayerController(int playerId, int controller) =>
        Player(playerId).Controller = controller;
    public void SetPlayerSlotState(int playerId, int state) => Player(playerId).SlotState = state;
    public void SetPlayerRacePreference(int playerId, int race) =>
        Player(playerId).RacePreference = race;
    public void SetPlayerName(int playerId, string name) => this.AssignPlayerName(Player(playerId), name);

    public Vec2? GetPlayerStartLocationPosition(int playerId)
    {
        int index = Player(playerId).StartLocation;
        return StartLocations.TryGetValue(index, out Vec2 position) ? position : null;
    }

    internal void ResolveLocalPlayerIfUnset()
    {
        if (_localPlayerAssignedByMap) return;
        int found = -1;
        foreach (PlayerState player in AllPlayers())
        {
            if (player.Number < 0 || player.Number >= 12) continue;
            if (player.Controller != 0) continue;
            if (found >= 0 && player.Number >= found) continue;
            found = player.Number;
        }
        if (found < 0 || found == _localPlayerId) return;
        _localPlayerId = found;
        _localPlayerAssignedByMap = true;
    }

    public void BindNeutralPassiveAlliance()
    {
        PlayerState neutral = Player(15);
        foreach (PlayerState player in AllPlayers().Where(player =>
                    player.Number is >= 0 and < 12).ToArray())
        {
            player.Alliances.TryAdd((15, 0), true);
            neutral.Alliances.TryAdd((player.Number, 0), true);
        }
    }

    public void InitializePlayerAlliances(ET.OpenWC3.MapBrowser.MapInfo? map = null,
        bool lobbyTeamsOverridden = false)
    {
        for (int source = 0; source < 16; source++)
        for (int target = 0; target < 16; target++)
        {
            PlayerState a = Player(source), b = Player(target);
            bool activePair = source != target && source < 12 && target < 12
                && a.Controller != 5 && b.Controller != 5 && a.SlotState != 0 && b.SlotState != 0
                && a.States.GetValueOrDefault(11) == 0 && b.States.GetValueOrDefault(11) == 0;
            bool teammates = activePair && a.Team == b.Team;
            ET.OpenWC3.MapBrowser.MapForceInfo? force = null;
            if (map?.UsesCustomForces == true && !lobbyTeamsOverridden)
            {
                force = source < 12 && target < 12
                    ? map.Value.Forces.Cast<ET.OpenWC3.MapBrowser.MapForceInfo?>()
                        .FirstOrDefault(f => f.Value.ContainsPlayer(source) && f.Value.ContainsPlayer(target))
                    : null;
                teammates = activePair && force != null
                    && (force.Value.Flags & ET.OpenWC3.MapBrowser.MapForceInfo.AlliedFlag) != 0;
            }
            bool neutralPair = (a.Controller is 2 or 3 && b.Controller is >= 0 and <= 3)
                || (b.Controller is 2 or 3 && a.Controller is >= 0 and <= 3);
            a.Alliances.TryAdd((target, 0), source == target || source == 15 || target == 15);
            for (int type = 1; type <= 7; type++)
                a.Alliances.TryAdd((target, type), source == target);
            if (neutralPair || teammates) a.Alliances[(target, 0)] = true;
            if (teammates)
                for (int type = 1; type <= 4; type++) a.Alliances[(target, type)] = true;
            bool sharedVision = source != target && (force == null ? teammates
                : activePair
                    && (force.Value.Flags & ET.OpenWC3.MapBrowser.MapForceInfo.SharedVisionFlag) != 0);
            if (sharedVision) a.Alliances[(target, 5)] = true;
            if (force != null && source != target && activePair)
            {
                if ((force.Value.Flags & ET.OpenWC3.MapBrowser.MapForceInfo.SharedControlFlag) != 0)
                    a.Alliances[(target, 6)] = true;
                if ((force.Value.Flags & ET.OpenWC3.MapBrowser.MapForceInfo.SharedAdvancedControlFlag) != 0)
                    a.Alliances[(target, 7)] = true;
            }
            if (activePair && (force == null ? teammates
                : (force.Value.Flags & ET.OpenWC3.MapBrowser.MapForceInfo.AlliedVictoryFlag) != 0))
                a.States[8] = 1;
        }
    }

    public void InitializePlayerConfiguration(ET.OpenWC3.MapBrowser.MapInfo? map,
        int[] playerTeams, Func<int, string> resolveName, int localPlayerId,
        bool lobbyTeamsOverridden = false)
    {
        if (map?.Players != null)
        {
            foreach (ET.OpenWC3.MapBrowser.MapPlayerInfo info in map.Value.Players)
            {
                PlayerState player = Player(info.Id);
                player.Controller = MapController(info.Controller);
                player.RacePreference = info.Race;
                player.Color = info.Id;
                player.SlotState = info.Controller is 1 or 2 ? 2 : 0;
                player.Team = info.Id;
                if (resolveName?.Invoke(info.Id) is string name) this.AssignPlayerName(player, name);
                StartLocations[info.Id] = new Vec2(info.StartX, info.StartY);
                player.StartLocation = info.Id;
            }
        }
        if (playerTeams != null)
            for (int id = 0; id < playerTeams.Length && id < 16; id++)
                if (playerTeams[id] >= 0) Player(id).Team = playerTeams[id];
        if (localPlayerId >= 0)
        {
            _localPlayerId = localPlayerId;
            _localPlayerAssignedByMap = true;
        }
        ResolveLocalPlayerIfUnset();
        BindNeutralPassiveAlliance();
        InitializePlayerAlliances(map, lobbyTeamsOverridden);
        foreach (UnitLegacy unit in World.Units) this.RefreshAllianceVision(unit);
    }

    static int MapController(int controller) => controller switch
    {
        1 => 0,
        3 => 4,
        4 => 3,
        _ => controller,
    };

    public void ReleaseUnitHandles(UnitLegacy unit)
    {
        if (unit == null) return;
        War3ItemOps.RemoveInventory(World, unit);
        _unitDropSets.Remove(unit);
        War3StockOps.RemoveShop(World, unit);
    }

    public void ApplyFogModifiers(ET.OpenWC3.War3FogOfWar fog, bool afterUnits)
    {
        if (fog == null) return;
    }

    public void ApplyPlacedUnitState(UnitLegacy unit, MapUnit? placedSource)
    {
        if (unit == null || placedSource is not MapUnit placed) return;
        placed.ApplyInstancePresentation(unit);
        unit.Ai.IsCreepGuard = placed.Player == 12;
        if (placed.Player == 12 || placed.Player >= 13) unit.Ai.GuardPosition = new Vec2(placed.X, placed.Y);
        if (placed.Player == 12) unit.AutoAttack = true;
        else if (placed.Player >= 13) unit.AutoAttack = false;
        if (placed.TargetAcquisition > 0) unit.AcquisitionRange = placed.TargetAcquisition;
        else if (placed.TargetAcquisition == -2) unit.AcquisitionRange = 200f;
        if (placed.HeroStr > 0) SetHeroStat(unit, 0, placed.HeroStr, true);
        if (placed.HeroAgi > 0) SetHeroStat(unit, 1, placed.HeroAgi, true);
        if (placed.HeroInt > 0) SetHeroStat(unit, 2, placed.HeroInt, true);
        if (placed.DroppedItemSets.Count > 0)
            _unitDropSets[unit] = placed.DroppedItemSets;
        if (JassIdleWorkerSystem.IsGoldMineUnit(this, unit))
        {
            unit.ResourceAmount = Math.Max(0, placed.GoldAmount);
        }

        foreach (MapUnitAbilityModification modification in placed.AbilityModifications)
        {
            Ability ability = unit.Abilities.Get(modification.AbilityId);
            if (ability == null) continue;
            ability.AutoCastActive = modification.ActiveForAutocast;
            if (modification.HeroAbilityLevel > 0)
                SetAbilityLevel(unit, modification.AbilityId, modification.HeroAbilityLevel);
        }

        Hero hero = unit.Abilities.Get<Hero>();
        if (hero != null)
            hero.SkillPoints = Math.Max(0, hero.HeroLevel - unit.Abilities
                .Where(ability => ability.Learnable)
                .Sum(ability => Math.Max(0, ability.Level)));

        foreach (MapUnitInventoryItem placedItem in placed.Inventory)
        {
            ItemRef item = CreateItem(FourCC(placedItem.TypeId), unit.Pos);
            if (item == null) continue;
            if (!AddItem(unit, item, placedItem.Slot, fireEvent: false))
                RemoveItem(item);
        }
        if (placed.Mana >= 0) SetUnitState(unit, 2, placed.Mana);
        if (placed.Hitpoints >= 0) SetUnitState(unit, 0, unit.MaxLife * (placed.Hitpoints / 100f));
    }
}