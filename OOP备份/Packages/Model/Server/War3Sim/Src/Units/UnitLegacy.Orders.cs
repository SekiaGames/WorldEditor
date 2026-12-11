namespace ET.OpenWC3;

// 订单/技能/武器门面方法


public sealed partial class UnitLegacy
{
    public COrder Current => HasOrders ? OrdersRaw.Current : null;
    // 67b5b0 resets its own waiting orders before writing the new +58 player.
    // Raw native bit producers remain projected from explicit hidden/retired state.
    // Simulation execution lookup; the public command remains a native data shape.
    public ET.OpenWC3.Pathing.MovementExecution ActiveMovement => ET.OpenWC3.Pathing.MoveReqPolicy.MoverOf(this);
    public CAbilityAttack Attack { get => Abilities.Attack; set => Abilities.Attack = value; }
    // 46f440 queries existing abilities; creation is an explicit operation.
    public ET.OpenWC3.Pathing.CAbilityMove MovementAbility => Abilities.Move;
    internal CAbilityRally RallyAbility => Abilities.Rally;

    internal bool AttachAbility(Ability a, bool initializeInWorld)
    {
        if (!Abilities.AddRegistration(a)) return false;
        long registration = a.AttachmentVersion;
        if (initializeInWorld) Abilities.SpawnRegistration(a, registration);
        return Abilities.IsExactRegistration(a, registration);
    }
    public void ForceCast<T>(UnitLegacy target = null, Vec2 point = default) where T : Ability
    { var ab = Abilities.Get<T>(); if (ab != null) this.ForceIssue(new CastOrder { Ability = ab, Target = target, Point = point }); }
    public int QueuedOrderCount => HasOrders ? OrdersRaw.Queue.Count : 0;
    public string QueuedOrderKinds
    {
        get
        {
            if (!HasOrders || OrdersRaw.Queue.Count == 0) return string.Empty;
            System.Text.StringBuilder builder = new();
            int count = 0;
            foreach (COrder order in OrdersRaw.Queue)
            {
                if (count++ > 0) builder.Append(',');
                builder.Append(ET.OpenWC3.OrderKindMapping.Map(order, 0));
                if (count >= 8) break;
            }
            return builder.ToString();
        }
    }
}
