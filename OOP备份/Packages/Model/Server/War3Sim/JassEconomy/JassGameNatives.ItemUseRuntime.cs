﻿using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly List<Ability> _activeItemCasts = new();

    internal bool? TryUseRuntimeItemAbility(in ItemUseRequest request)
    {
        var unit = request.unit;
        ItemRef item = request.item;
        var target = request.target;
        var point = request.point;
        var sequence = request.sequence;
        var beforeConsume = request.beforeConsume;
        var deferCompletion = request.deferCompletion;
        foreach (string rawcode in sequence)
        {
            AbilityTypeData data = ItemAbilityDefinition(item, rawcode);
            if (data == null) continue;
            var generic = new ObjectDataAbility();
            generic.BindObjectData(rawcode, data, initialLevel: 1, false);
            Ability ability = RuntimeAbilityFactory.Specialize(generic, data, Objects,
                false);
            if (ability is ObjectDataAbility) continue;
            if (ability.IsPassive || ability is AuraAbility) continue;
            ability.Owner = unit;
            ability.SourceItem = item;
            UnitLegacy recipient = ability.TargetMode is AbilityTargetMode.Unit
                or AbilityTargetMode.UnitOrPoint ? target : null;
            Vec2 castPoint = recipient?.Pos ?? (point.X == 0 && point.Y == 0 ? unit.Pos : point);
            if (item.Powerup && ability is RuntimeSpiritLinkAbility link)
            {
                link.OnEffect(unit, unit.Pos);
                link.PlayInstantItemEffect(unit, unit.Pos);
            }
            else
            {
                if (!item.Powerup && !ability.CheckCanUse(recipient, castPoint)) return false;
                if (ability.ExpectedChannelDuration > 0) unit.CancelOrders();
                ability.Begin(recipient, castPoint);
                if (ability.IsChanneling)
                {
                    if (item.Removed || item.Owner != unit) ability.CancelCast();
                    else _activeItemCasts.Add(ability);
                }
            }
            if (!deferCompletion) BeginItemCooldown(item, ability);
            if (!deferCompletion) CompleteItemUse(item, new EventContext
            {
                Event = GameEvent.ItemUsed,
                Source = unit,
                Target = recipient ?? unit,
                Point = castPoint,
                OrderTargetUnit = recipient,
            }, beforeConsume);
            return true;
        }
        return null;
    }

    internal bool UseScriptItemCarrier(in ItemUseRequest request)
    {
        var unit = request.unit;
        ItemRef item = request.item;
        var target = request.target;
        var point = request.point;
        var activeAbility = request.activeAbility;
        var beforeConsume = request.beforeConsume;
        var deferCompletion = request.deferCompletion;
        if (deferCompletion) return false;
        Vec2 effectPoint = target?.Pos ?? (point.X == 0 && point.Y == 0 ? unit.Pos : point);
        if (activeAbility != null)
        {
            AbilityTypeData activeData = ItemAbilityDefinition(item, activeAbility);
            Ability activeRuntime = CreateInventoryItemAbility(activeAbility, activeData);
            if (activeRuntime != null) BeginItemCooldown(item, activeRuntime);
        }
        CompleteItemUse(item, new EventContext
        {
            Event = GameEvent.ItemUsed,
            Source = unit,
            Target = target ?? unit,
            Point = effectPoint,
            OrderTargetUnit = target,
        }, beforeConsume);
        return true;
    }
}