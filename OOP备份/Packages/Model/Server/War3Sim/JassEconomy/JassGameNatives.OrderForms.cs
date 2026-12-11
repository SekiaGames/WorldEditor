﻿using System;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    bool? TryIssueFormOrder(ref JassOrderRequest request)
    {
        var unit = request.UnitLegacy;
        var orderId = request.OrderId;
        var target = request.Target;
        var point = request.Point;
        int rootDirection = orderId != 0 ? orderId : OrderId(request.Normalized());
        if (rootDirection is 852507 or 852508
            || rootDirection == 851971 && target != null
                && unit.GetAbility<RuntimeCoupleAbility>()?.CheckTarget(target, target.Pos) == true)
        {
            var couple = unit.GetAbility<RuntimeCoupleAbility>();
            if (couple == null || point.HasValue || rootDirection == 852507 && target == null
                || !couple.CheckBeforeQueue(target, target?.Pos ?? unit.Pos)) return false;
            unit.Issue(new CastOrder
            {
                Ability = couple,
                Target = target,
                Point = target?.Pos ?? unit.Pos,
                JassOrderId = target != null ? 852507 : 852508,
                EventTargetKind = target != null ? EventTargetKind.UnitLegacy : EventTargetKind.None,
            });
            return true;
        }
        if (rootDirection is 852531 or 852532)
        {
            var form = unit.Abilities.OfType<RuntimeAlternateFormAbility>()
                .FirstOrDefault(a => a.BaseCode.Equals("Aave", StringComparison.OrdinalIgnoreCase));
            if (form == null || target != null || point.HasValue || form.IsDisabled
                || !form.CheckCastOrder(rootDirection) || !form.CheckCanUse(null, unit.Pos)) return false;
        }
        if (rootDirection == 852513)
            return target == null && !point.HasValue
                && unit.GetAbility<RuntimeManaFlareAbility>()?.TryDeactivate() == true;
        if (rootDirection is 852165 or 852166)
        {
            var root = unit.GetAbility<RuntimeRootAbility>();
            if (root == null || target != null || (rootDirection == 852165) != point.HasValue
                || !root.CheckCastOrder(rootDirection)
                || !root.CheckBeforeQueue(null, point ?? unit.Pos)) return false;
            unit.Issue(new CastOrder
            {
                Ability = root,
                Point = point ?? unit.Pos,
                JassOrderId = rootDirection,
                EventTargetKind = point.HasValue ? EventTargetKind.Point : EventTargetKind.None,
            });
            return true;
        }
        return null;
    }
}