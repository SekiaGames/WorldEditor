using System;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;

public sealed class PlayerPickupItemOrder : COrder
{
    internal readonly EntityRef<JassGameNatives> _ownerRef;
    internal JassGameNatives _owner => _ownerRef.Entity;
    internal readonly EntityRef<JassGameNatives.ItemRef> _item;
    internal readonly Func<UnitLegacy,JassGameNatives.ItemRef,bool> _canPick;
    internal readonly Action<UnitLegacy,JassGameNatives.ItemRef> _addItem;
    internal readonly bool _hasPickFields;
    internal MovementExecution _move;

    public PlayerPickupItemOrder(JassGameNatives owner, JassGameNatives.ItemRef item, Func<UnitLegacy,JassGameNatives.ItemRef,bool> canPick = null, Action<UnitLegacy,JassGameNatives.ItemRef> addItem = null)
    {
        _ownerRef = owner;
        _item = item;
        _canPick = canPick;
        _addItem = addItem;
        _hasPickFields = canPick != null && addItem != null;
        JassOrderId = 851986;
    }

    internal float Range => _owner?.World?.GameplayConfigOrNull?.PickupItemRange ?? 250f;
}

public sealed class PlayerDropItemPointOrder : COrder
{
    internal readonly EntityRef<JassGameNatives> _ownerRef;
    internal JassGameNatives _owner => _ownerRef.Entity;
    internal readonly Func<UnitLegacy,JassGameNatives.ItemRef,Vec2,bool> _drop;
    internal readonly EntityRef<JassGameNatives.ItemRef> _item;
    internal readonly Vec2 _destination;
    internal MovementExecution _move;

    public PlayerDropItemPointOrder(JassGameNatives owner, Func<UnitLegacy,JassGameNatives.ItemRef,Vec2,bool> drop, JassGameNatives.ItemRef item, Vec2 destination)
    {
        _drop = drop;
        _item = item;
        _destination = destination;
        JassOrderId = 851972;
    }

    internal const float DropRange = 96f;
}

public sealed class ItemTargetDeliveryOrder : COrder
{
    internal readonly EntityRef<JassGameNatives> _ownerRef;
    internal JassGameNatives _owner => _ownerRef.Entity;
    internal readonly bool _pawn;
    internal readonly EntityRef<JassGameNatives.ItemRef> _item;
    internal readonly UnitLegacy _target;
    internal MovementExecution _move;

    public ItemTargetDeliveryOrder(JassGameNatives owner, JassGameNatives.ItemRef item, UnitLegacy target, bool pawn)
    {
        _ownerRef = owner;
        _item = item;
        _target = target;
        _pawn = pawn;
        JassOrderId = 852001;
        EventTargetKind = EventTargetKind.UnitLegacy;
    }

    internal float Range => _pawn
        ? _owner?.World?.GameplayConfigOrNull?.PawnItemRange ?? 300f
        : _owner?.World?.GameplayConfigOrNull?.GiveItemRange ?? 150f;
}
