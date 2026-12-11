
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public const int OrderStop = 851972;
    public const int OrderHoldPosition = 851993;
    public const int OrderCancel = 851976;

    public bool IssueImmediateOrder(UnitLegacy unit, string orderName)
    {
        if (unit == null || !unit.Alive) return false;
        var request = new JassOrderRequest(unit, 0, orderName, null, null);
        return IssueImmediateOrder(ref request);
    }

    bool IssueImmediateOrder(ref JassOrderRequest request)
    {
        var unit = request.UnitLegacy;
        var orderId = request.OrderId;
        COrder order;
        if (orderId == OrderHoldPosition || request.NameIs("holdposition"))
            order = new COrder(OrderHoldPosition);
        else if (orderId == OrderStop || request.NameIs("stop"))
            order = new COrder(OrderStop);
        else
        {
            if (orderId == 852022 || request.NameIs("autoharvestlumber"))
            {
                int tree = FindHarvestTree(unit.Pos, 900f);
                return tree >= 0 && IssuePlayerHarvest(unit, tree);
            }
            if (orderId == OrderCancel || request.NameIs("cancel"))
                return CancelPlayerTraining(unit) || CancelPlayerConstruction(unit);
            if (orderId != 0)
            {
                string trainRawcode = Rawcode(orderId);
                if (UnitIsBuilding(trainRawcode)
                    && UnitUpgradeTargets(unit.TypeId, trainRawcode))
                    return IssuePlayerUpgrade(unit.PlayerId, unit, trainRawcode, out _);
                if (UnitTrains(unit.TypeId, trainRawcode))
                    return IssuePlayerTrain(unit, trainRawcode, out _);
            }
            bool activateDefend = orderId == 852055 || request.NameIs("defend");
            bool deactivateDefend = orderId == 852056 || request.NameIs("undefend");
            Ability ability;
            if (activateDefend || deactivateDefend)
            {
                RuntimeDefendAbility defend = unit.GetAbility<RuntimeDefendAbility>();
                if (defend == null || defend.Active == activateDefend) return false;
                ability = defend;
            }
            else ability = FindAbility(unit, orderId, request.Normalized(), EventTargetKind.None);
            if (ability == null) return UnresolvedOrder(unit, orderId, request.Normalized());
            order = new CastOrder { Ability = ability };
            if (!ET.OpenWC3.War3UnitBridge.AllowsImmediateOrder(ability, orderId)) return false;
        }
        return SubmitJassOrder(ref request, order);
    }

    public bool CancelPlayerTraining(UnitLegacy producer) =>
        producer?.GetAbility<RuntimeProductionQueueAbility>()?.CancelActive() == true;
}