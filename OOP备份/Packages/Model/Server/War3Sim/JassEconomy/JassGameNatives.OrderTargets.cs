using System;
using System.Linq;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public bool IssueOrder(UnitLegacy unit, int orderId, string orderName, int destructableId)
    {
        if (unit?.Alive != true || destructableId < 0) return false;
        int direction = orderId != 0 ? orderId : OrderId(orderName);
        string name = (orderName ?? "").Trim().ToLowerInvariant();
        bool harvest = direction is 852018 or 852185 or 851971
            || name is "harvest" or "acolyteharvest" or "smart";
        return harvest && IssuePlayerHarvest(unit, destructableId);
    }

    bool IssueUnitTargetOrder(ref JassOrderRequest request)
    {
        var unit = request.UnitLegacy;
        var orderId = request.OrderId;
        var target = request.Target;
        COrder order;
        if ((orderId == 851971 || request.NameIs("smart")) && unit.HarvestCargo > 0
            && target.PlayerId == unit.PlayerId && IsHarvestDropOff(target))
            return IssuePlayerReturnResources(unit, target);
        if (orderId == 852024 || request.NameIs("repair"))
            return target.IsBuilding && target.GetAbility<ConstructionProgress>() != null
                ? IssuePlayerResumeConstruction(unit, target)
                : IssuePlayerRepair(unit, target);
        if (orderId is 852018 or 852185 || request.NameIs("harvest") || request.NameIs("acolyteharvest")
            || (orderId == 851971 || request.NameIs("smart")) && target.ResourceAmount > 0)
            return IssuePlayerHarvest(unit, target, target.Pos);
        if (request.NameIs("entangleinstant") && GoldMineIdentity.IsOrdinary(target)
            && unit.TypeId?.ToLowerInvariant() is "etol" or "etoa" or "etoe")
            return EntangleGoldMineUnit(unit, target) != null;
        if (orderId == 851983 || request.NameIs("attack"))
        {
            if (!unit.Weapons.Weapons.Any(w => w.IsEnabledFor(unit)
                && w.CanDamageTargetState(unit, target))) return false;
            order = new COrderTarget(target.Pos, 851983) { Target = target };
        }
        else if ((orderId == 851971 || request.NameIs("smart"))
            && target.GetAbility<CAbilityWarp>()?.Active == true && target.WaygateConfigured)
            order = CAbilityMove.CreateSmartTarget(target);
        else if (orderId == 851971 || request.NameIs("smart"))
        {
            if (UnitCargoHoldOps.TrySmartOrder(unit, target, out COrder transportOrder))
                order = transportOrder;
            else
            {
                if (!this.PlayerAllied(unit.PlayerId, target.PlayerId) && unit.CanAttack
                    && !unit.Weapons.Weapons.Any(w => w.IsEnabledFor(unit)
                        && w.CanDamageTargetState(unit, target))) return false;
                order = this.PlayerAllied(unit.PlayerId, target.PlayerId)
                    ? CAbilityMove.CreateSmartTarget(target)
                    : unit.CanAttack
                        ? new COrderTarget(target.Pos, 851971) { Target = target }
                        : CAbilityMove.CreateSmartTarget(target);
            }
        }
        else
        {
            Ability ability = FindAbility(unit, orderId, request.Normalized(), EventTargetKind.UnitLegacy);
            if (ability == null) return UnresolvedOrder(unit, orderId, request.Normalized());
            if (!ability.CheckTarget(target, target.Pos)) return false;
            order = new CastOrder { Ability = ability, Target = target, Point = target.Pos };
        }
        return SubmitJassOrder(ref request, order);
    }

    bool IssuePointTargetOrder(ref JassOrderRequest request)
    {
        var unit = request.UnitLegacy;
        var orderId = request.OrderId;
        var point = request.Point;
        COrder order;
        if (orderId != 0)
        {
            string buildRawcode = this.Rawcode(orderId);
            if (this.UnitIsBuilding(buildRawcode) && WorkerCanBuild(unit, buildRawcode))
                return IssuePlayerBuild(unit, buildRawcode, point.Value, null, out _, out _);
        }
        if (orderId == 851980 || request.NameIs("setrally"))
            order = CAbilityRally.CreateRequest(point.Value, source: unit.PlayerId);
        else if (orderId == 851983 || request.NameIs("attack"))
            order = new COrderTarget(point.Value);
        else if (orderId == 851990 || request.NameIs("patrol"))
            order = new COrderTarget(point.Value, 851990);
        else if (orderId == 851986 || request.NameIs("move"))
            order = new COrderTarget(point.Value, 851986);
        else if (orderId == 851971 || request.NameIs("smart"))
            order = new COrderTarget(point.Value, 851971);
        else
        {
            Ability ability = FindAbility(unit, orderId, request.Normalized(), EventTargetKind.Point);
            if (ability == null) return UnresolvedOrder(unit, orderId, request.Normalized());
            order = new CastOrder { Ability = ability, Point = point.Value };
        }
        return SubmitJassOrder(ref request, order);
    }

    internal bool SubmitJassOrder(ref JassOrderRequest request, COrder order)
    {
        var unit = request.UnitLegacy;
        var orderId = request.OrderId;
        var target = request.Target;
        var point = request.Point;
        order.JassOrderId = orderId != 0 ? orderId : OrderId(request.Normalized());
        order.EventTargetKind = target != null ? EventTargetKind.UnitLegacy
            : point.HasValue ? EventTargetKind.Point : EventTargetKind.None;
        if (point.HasValue && order is COrderTarget { IsPointAttackCommand: true })
            unit.Orders.IssueNativePointAttack(order);
        else unit.Issue(order);
        return true;
    }

    internal Ability FindAbility(UnitLegacy unit, int orderId, string orderName, EventTargetKind targetKind)
    {
        int directionId = orderId != 0 ? orderId : OrderId(orderName);
        if (directionId == 852173 && targetKind == EventTargetKind.UnitLegacy)
            return unit.Abilities.OfType<RuntimeFlamingArrowsAbility>().FirstOrDefault();
        if (directionId == 852243 && targetKind == EventTargetKind.UnitLegacy)
            return unit.Abilities.OfType<RuntimeColdArrowsAbility>().FirstOrDefault();
        if (directionId is 852589 or 852590) return unit.GetAbility<RuntimeManaShieldAbility>();
        if (directionId is 852090 or 852091) return unit.GetAbility<RuntimeDivineShieldAbility>();
        if (directionId is 852507 or 852508) return unit.GetAbility<RuntimeCoupleAbility>();
        if (directionId is 852512 or 852513) return unit.GetAbility<RuntimeManaFlareAbility>();
        if (directionId is 852165 or 852166) return unit.GetAbility<RuntimeRootAbility>();
        if (RuntimeAlternateFormAbility.IsDirectionalOrder(directionId))
            return unit.Abilities.OfType<RuntimeAlternateFormAbility>()
                .FirstOrDefault(a => a.ForwardOrderId == directionId
                    || a.ReverseOrderId == directionId);
        if (!string.IsNullOrEmpty(orderName) && orderName.Length >= 4)
        {
            Ability byRawcode = unit.Abilities.Get(orderName[..4]);
            if (byRawcode != null) return byRawcode;
        }
        foreach (Ability ability in unit.Abilities.Items)
        {
            if (ability.OrderId == null) continue;
            if (ability.OrderId.Equals(orderName, StringComparison.OrdinalIgnoreCase)) return ability;
            if (orderId != 0 && OrderId(ability.OrderId) == orderId) return ability;
        }
        return null;
    }

    internal bool UnresolvedOrder(UnitLegacy unit, int orderId, string orderName)
    {
        ET.Log.Warning($"[jass-order] unresolved unit={unit?.TypeId} "
            + $"order={(orderId != 0 ? $"0x{orderId:X}" : orderName)} abilities="
            + string.Join(',', unit?.Abilities.Items.Select(ability =>
                $"{ability.Rawcode}:{ability.OrderId}") ?? Array.Empty<string>()));
        return false;
    }

    static bool IsHarvestDropOff(UnitLegacy unit) =>
        unit != null && unit.IsBuilding && PlayerHarvestOrder.HallIds.Contains(unit.TypeId);
}