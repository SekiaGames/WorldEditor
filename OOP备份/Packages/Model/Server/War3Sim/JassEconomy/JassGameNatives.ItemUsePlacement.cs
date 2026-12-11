using System;
using System.Linq;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    bool? TryApproachItemPlacement(ref ItemUseRequest request)
    {
        var unit = request.unit;
        ItemRef item = request.item;
        var target = request.target;
        ItemRef targetItem = request.targetItem;
        var point = request.point;
        var activeAbility = request.activeAbility;
        if (!item.Powerup && target == null && targetItem == null && activeAbility != null)
        {
            AbilityTypeData definition = ItemAbilityDefinition(item, activeAbility);
            Ability placement = CreateInventoryItemAbility(activeAbility, definition);
            bool build = TryResolveItemBuildRawcode(unit, definition, out string building);
            if (build || placement is RuntimeWardAbility or RuntimeHealingWardAbility
                or RuntimeSentryWardAbility)
            {
                if (placement == null) return false;
                placement.Owner = unit;
                placement.SourceItem = item;
                if (!placement.CheckCastAvailability()) return false;
                if (build && !TryGetItemBuildPlacement(unit, building, point,
                    ResolveConstructionMask(building), out point, out _)) return false;
                float range = Math.Max(0, RuntimeAbilityNumbers.ReadFloat(definition, "Rng", 1, 0));
                if (MathF.Max(0, Vec2.Dist(unit.Pos, point) - unit.CollisionSize) > range)
                {
                    if (unit.Snared || !unit.CanMove) return false;
                    return War3ItemPlacementOps.Enqueue(World, this, unit, item, point, range);
                }
            }
        }
        request = new ItemUseRequest(request.unit, request.item, request.target,
            request.targetItem, point, request.itemData, request.activeAbility,
            request.sequence, request.beforeConsume, request.deferCompletion);
        return null;
    }

    bool UseItemWidgetTarget(in ItemUseRequest request)
    {
        var unit = request.unit;
        ItemRef item = request.item;
        ItemRef targetItem = request.targetItem;
        var sequence = request.sequence;
        var beforeConsume = request.beforeConsume;
        var deferCompletion = request.deferCompletion;
        if (targetItem.Removed || targetItem.Life <= 0) return false;
        string rawcode = sequence.FirstOrDefault();
        AbilityTypeData data = ItemAbilityDefinition(item, rawcode);
        if (!ItemAbilityTargetsItems(data)) return false;
        Ability ability = CreateInventoryItemAbility(rawcode, data);
        if (ability == null) return false;
        ability.Owner = unit;
        ability.SourceItem = item;
        if (!ability.CheckCastAvailability()) return false;
        Vec2 castPoint = targetItem.Owner?.Pos ?? targetItem.Position;
        if (Vec2.Dist(unit.Pos, castPoint) > ability.CastRange) return false;
        ability.BeginItem(targetItem, castPoint);
        if (!deferCompletion) BeginItemCooldown(item, ability);
        if (!deferCompletion) CompleteItemUse(item, new EventContext
        {
            Event = GameEvent.ItemUsed,
            Source = unit,
            Target = unit,
            Point = castPoint,
        }, beforeConsume);
        return true;
    }

    bool? TryUseBuildingItem(in ItemUseRequest request)
    {
        var unit = request.unit;
        ItemRef item = request.item;
        var point = request.point;
        var sequence = request.sequence;
        var beforeConsume = request.beforeConsume;
        var deferCompletion = request.deferCompletion;
        foreach (string abilityId in sequence)
        {
            AbilityTypeData abilityData = ItemAbilityDefinition(item, abilityId);
            if (!TryResolveItemBuildRawcode(unit, abilityData, out string buildingId)) continue;
            float duration = RuntimeAbilityNumbers.ReadFloat(abilityData, "Dur", 1, 0f);
            if (!IssueItemBuild(unit, buildingId, point, ResolveConstructionMask(buildingId),
                duration, out Vec2 snapped, out _)) return false;
            if (!deferCompletion) CompleteItemUse(item, new EventContext
            {
                Event = GameEvent.ItemUsed,
                Source = unit,
                Target = unit,
                Point = snapped,
            }, beforeConsume);
            return true;
        }
        return null;
    }


}