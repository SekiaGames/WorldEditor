using System;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly struct ItemUseRequest
    {
        public readonly UnitLegacy unit;
        public readonly EntityRef<ItemRef> item;
        public readonly UnitLegacy target;
        public readonly EntityRef<ItemRef> targetItem;
        public readonly Vec2 point;
        public readonly ItemTypeData itemData;
        public readonly string activeAbility;
        public readonly string[] sequence;
        public readonly Action beforeConsume;
        public readonly bool deferCompletion;

        public ItemUseRequest(UnitLegacy unit, ItemRef item, UnitLegacy target,
            ItemRef targetItem, Vec2 point, ItemTypeData itemData, string activeAbility,
            string[] sequence, Action beforeConsume, bool deferCompletion)
        {
            this.unit = unit;
            this.item = item;
            this.target = target;
            this.targetItem = targetItem;
            this.point = point;
            this.itemData = itemData;
            this.activeAbility = activeAbility;
            this.sequence = sequence;
            this.beforeConsume = beforeConsume;
            this.deferCompletion = deferCompletion;
        }
    }

    ItemUseRequest ResolveItemUseRequest(UnitLegacy unit, ItemRef item, Vec2 point,
        UnitLegacy targetUnit, ItemRef targetItem, Action beforeConsume, string powerupChild,
        bool deferCompletion)
    {
        ItemTypeData itemData = GetItemRuntimeData(item);
        string activeAbility = RuntimeItemAbilityResolution
            .ResolveActiveAbility(Objects, itemData);
        string[] sequence = powerupChild != null ? new[] { powerupChild }
            : activeAbility != null ? new[] { activeAbility }
            : RuntimeItemAbilityResolution.ReadAbilityIds(itemData)
                .Where(id => !RuntimeItemAbilityResolution.IsPassiveAbility(
                    Objects, Objects?.GetAbility(id))).ToArray();
        return new ItemUseRequest(unit, item, targetUnit, targetItem, point, itemData,
            activeAbility, sequence, beforeConsume, deferCompletion);
    }

    public bool UseItem(UnitLegacy unit, ItemRef item, Vec2 point = default, UnitLegacy targetUnit = null,
        ItemRef targetItem = null, Action beforeConsume = null, string powerupChild = null,
        bool deferCompletion = false)
    {
        if (unit == null || item?.Owner != unit || item.Removed) return false;
        if (!unit.HasUsableInventory) return false;
        if (powerupChild == null && ItemCooldownRemaining(item) > 0f) return false;
        var request = ResolveItemUseRequest(unit, item, point, targetUnit, targetItem,
            beforeConsume, powerupChild, deferCompletion);
        if (TryApproachItemPlacement(ref request) is bool placementResult) return placementResult;
        if (request.targetItem != null) return UseItemWidgetTarget(request);
        if (TryUseBuildingItem(request) is bool buildResult) return buildResult;
        if (TryUseTownPortalItem(request) is bool portalResult) return portalResult;
        if (TryUseRestorationItem(request) is bool restoreResult) return restoreResult;
        if (TryUseSummoningItem(request) is bool summonResult) return summonResult;
        if (TryExecutePermanentItemAbility(unit, item, request.sequence, request.target,
            request.point, beforeConsume, deferCompletion)) return true;
        return TryUseRuntimeItemAbility(request) is bool runtimeResult
            ? runtimeResult : UseScriptItemCarrier(request);
    }
}