using System;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;

public sealed class RootOrder : COrder
{
    internal readonly ObjectDataAbility ability;
    internal readonly ObjectDataAbility host;
    internal readonly Vec2 point;
    internal readonly int orderId;
    internal MovementExecution _approach;
    internal bool _moving;
    internal bool _begun;
    internal bool _finished;
    internal float _remaining;

    public RootOrder(ObjectDataAbility ability, ObjectDataAbility host, Vec2 point, int orderId)
    {
        this.ability = ability;
        this.host = host;
        this.point = point;
        this.orderId = orderId;
        _approach = default;
    }

    internal bool Root => orderId == 852165;
}
