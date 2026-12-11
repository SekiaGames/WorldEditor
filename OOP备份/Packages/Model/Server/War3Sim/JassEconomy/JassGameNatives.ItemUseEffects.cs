using System;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    bool? TryUseTownPortalItem(in ItemUseRequest request)
    {
        var unit = request.unit;
        var item = request.item;
        var target = request.target;
        var point = request.point;
        var sequence = request.sequence;
        foreach (string rawcode in sequence)
        {
            AbilityTypeData data = ItemAbilityDefinition(item, rawcode);
            string baseCode = RuntimeAbilityNumbers.ResolveBaseCode(data);
            if (string.Equals(rawcode, "AItp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseCode, "AItp", StringComparison.OrdinalIgnoreCase))
                return BeginTownPortal(unit, item, target, point, rawcode);
        }
        return null;
    }

    bool? TryUseRestorationItem(in ItemUseRequest request)
    {
        var unit = request.unit;
        var item = request.item;
        var target = request.target;
        var point = request.point;
        var sequence = request.sequence;
        var beforeConsume = request.beforeConsume;
        var deferCompletion = request.deferCompletion;
        foreach (string rawcode in sequence)
        {
            AbilityTypeData data = ItemAbilityDefinition(item, rawcode);
            string baseCode = RuntimeAbilityNumbers.ResolveBaseCode(data);
            if (baseCode.Equals("AIhe", StringComparison.OrdinalIgnoreCase)
                || baseCode.Equals("AIma", StringComparison.OrdinalIgnoreCase)
                || baseCode.Equals("AIre", StringComparison.OrdinalIgnoreCase)
                || baseCode.Equals("AImr", StringComparison.OrdinalIgnoreCase)
                || baseCode.Equals("AIra", StringComparison.OrdinalIgnoreCase)
                || baseCode.Equals("AIha", StringComparison.OrdinalIgnoreCase))
            {
                var generic = new ObjectDataAbility();
                generic.BindObjectData(rawcode, data, initialLevel: 1, false);
                Ability restore = RuntimeAbilityFactory.Specialize(generic, data, Objects,
                    false);
                restore.Owner = unit;
                restore.SourceItem = item;
                UnitLegacy restoreTarget = restore.TargetMode == AbilityTargetMode.None ? null : target;
                Vec2 restorePoint = restoreTarget?.Pos ?? point;
                if (!restore.CheckCanUse(restoreTarget, restorePoint)) return false;
                restore.Begin(restoreTarget, restorePoint);
                if (!deferCompletion) BeginItemCooldown(item, restore);
                if (!deferCompletion) CompleteItemUse(item, new EventContext
                {
                    Event = GameEvent.ItemUsed,
                    Source = unit,
                    Target = unit,
                    Point = restorePoint,
                    OrderTargetUnit = restoreTarget,
                }, beforeConsume);
                return true;
            }
            if (!baseCode.Equals("AIrg", StringComparison.OrdinalIgnoreCase)) continue;
            var regeneration = new RuntimeItemRegenerationAbility(Objects);
            regeneration.Owner = unit;
            regeneration.SourceItem = item;
            regeneration.BindObjectData(rawcode, data, initialLevel: 1, false);
            regeneration.RefreshItemRegenerationData();
            UnitLegacy recipient = regeneration.NoTargetRequired ? unit : target;
            if (!regeneration.CheckTarget(recipient, recipient?.Pos ?? point)) return false;
            if (!regeneration.CheckCanUse(recipient, recipient?.Pos ?? point)) return false;
            regeneration.Begin(recipient, recipient?.Pos ?? point);
            if (!deferCompletion) BeginItemCooldown(item, regeneration);
            if (!deferCompletion) CompleteItemUse(item, new EventContext
            {
                Event = GameEvent.ItemUsed,
                Source = unit,
                Target = recipient,
                Point = recipient?.Pos ?? point,
                OrderTargetUnit = recipient,
            }, beforeConsume);
            return true;
        }
        return null;
    }

    bool? TryUseSummoningItem(in ItemUseRequest request)
    {
        var unit = request.unit;
        var item = request.item;
        var target = request.target;
        var point = request.point;
        var itemData = request.itemData;
        var sequence = request.sequence;
        var beforeConsume = request.beforeConsume;
        var deferCompletion = request.deferCompletion;
        Ability summonCast = null;
        string summonId = sequence.FirstOrDefault(id =>
            RuntimeAbilityNumbers.IsItemFigurineAbility(ItemAbilityDefinition(item, id)));
        if (summonId != null)
        {
            summonCast = CreateInventoryItemAbility(summonId, ItemAbilityDefinition(item, summonId));
            summonCast.Owner = unit;
            summonCast.SourceItem = item;
            if (!summonCast.CheckCanUse(null, point)) return false;
        }
        int summoned = RuntimeAbilityFactory.ExecuteItemSummons(Objects, unit, itemData, point,
            sequence, id => ItemAbilityDefinition(item, id));
        if (summonCast != null || summoned > 0)
        {
            if (summonCast != null)
            {
                summonCast.Begin(null, point);
                if (!deferCompletion) BeginItemCooldown(item, summonCast);
            }
            if (!deferCompletion) CompleteItemUse(item, new EventContext
            {
                Event = GameEvent.ItemUsed,
                Source = unit,
                Target = unit,
                Point = point,
                OrderTargetUnit = target,
            }, beforeConsume);
            return true;
        }
        return null;
    }

    bool BeginTownPortal(UnitLegacy hero, ItemRef item, UnitLegacy target, Vec2 point,
        string rawcode = "AItp")
    {
        if (hero?.Alive != true || !hero.IsHero || target?.Alive != true
            || target.PlayerId != hero.PlayerId || !target.IsBuilding
            || target.GetAbility<ConstructionProgress>() != null
            || hero.GetAbility<RuntimeTownPortalAbility>() != null) return false;
        AbilityTypeData data = ItemAbilityDefinition(item, rawcode);
        if (data == null) return false;
        RuntimeTownPortalAbility ability = null;
        ability = new RuntimeTownPortalAbility(
            (unit, destination) => destination,
            successful =>
            {
                if (!successful || item.Removed || item.Owner != hero) return;
                BeginItemCooldown(item, ability);
                CompleteItemUse(item, new EventContext
                {
                    Event = GameEvent.ItemUsed,
                    Source = hero,
                    Target = hero,
                    Point = target.Pos,
                    OrderTargetUnit = target,
                });
            });
        ability.BindObjectData(rawcode, data, initialLevel: 1, false);
        ability.RefreshTownPortalData();
        ability.Owner = hero;
        ability.SourceItem = item;
        hero.AddAbility(ability);
        if (!ability.CheckTarget(target, target.Pos))
        {
            hero.RemoveAbility(ability);
            return false;
        }
        hero.ForceIssue(new CastOrder
        {
            Ability = ability,
            Target = target,
            Point = target.Pos,
            EventTargetKind = EventTargetKind.UnitLegacy,
        });
        return true;
    }
}