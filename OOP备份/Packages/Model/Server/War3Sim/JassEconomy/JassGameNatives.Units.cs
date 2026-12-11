using System;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public float GetUnitX(UnitLegacy unit) => unit?.Pos.X ?? 0f;

    public float GetUnitY(UnitLegacy unit) => unit?.Pos.Y ?? 0f;

    public float GetUnitFacing(UnitLegacy unit) => unit == null ? 0f : unit.Facing * 180f / MathF.PI;

    public int GetUnitTypeId(UnitLegacy unit) => unit == null ? 0 : FourCC(unit.TypeId);

    public string GetUnitName(UnitLegacy unit) => unit?.Name ?? "";

    public int GetOwningPlayerId(UnitLegacy unit) => unit == null ? -1 : unit.PlayerId;

    public float GetUnitMoveSpeed(UnitLegacy unit) => unit?.MoveSpeed ?? 0f;

    public float GetUnitFlyHeight(UnitLegacy unit) => unit?.FlyHeight ?? 0f;

    public int GetResourceAmount(UnitLegacy unit) => unit?.ResourceAmount ?? 0;

    public void SetResourceAmount(UnitLegacy unit, int amount)
    {
        if (unit != null) unit.ResourceAmount = Math.Max(0, amount);
    }

    public int GetUnitUserData(UnitLegacy unit) => unit?.UserData ?? 0;

    public void SetUnitUserData(UnitLegacy unit, int data)
    {
        if (unit != null) unit.UserData = data;
    }

    public float GetUnitState(UnitLegacy unit, int state) => UnitState(unit, state);

    public bool IsUnitOwnedByPlayer(UnitLegacy unit, int playerId) =>
        unit != null && unit.PlayerId == playerId;

    public bool IsUnitAlly(UnitLegacy unit, int playerId) =>
        unit != null && PlayerAllied(unit.PlayerId, playerId);

    public bool IsUnitEnemy(UnitLegacy unit, int playerId) =>
        unit != null && !PlayerAllied(unit.PlayerId, playerId);

    public bool IsUnitInRange(UnitLegacy unit, UnitLegacy other, float range) =>
        unit != null && other != null && Vec2.Dist(unit.Pos, other.Pos) <= range;

    public bool IsUnitInRangeXY(UnitLegacy unit, float x, float y, float range) =>
        unit != null && Vec2.Dist(unit.Pos, new Vec2(x, y)) <= range;

    public bool IsUnitHidden(UnitLegacy unit) => unit is { Removed: false, Hidden: true };

    public bool IsUnitPaused(UnitLegacy unit) => unit?.State.Paused == true;

    public bool IsUnitIllusion(UnitLegacy unit) => unit?.IsIllusion == true;

    public bool IsUnitSleeping(UnitLegacy unit) => unit?.State.Sleeping == true;

    public bool IsUnitLoaded(UnitLegacy unit) => unit?.TransportUnit != null;

    public bool IsUnitInTransport(UnitLegacy unit, UnitLegacy transport) =>
        unit != null && ReferenceEquals(unit.TransportUnit, transport);

    public void ShowUnit(UnitLegacy unit, bool show)
    {
        if (unit != null) unit.Hidden = !show;
    }

    public void PauseUnit(UnitLegacy unit, bool paused)
    {
        if (unit != null) unit.State.Paused = paused;
    }

    public bool UnitAddType(UnitLegacy unit, int type) =>
        unit != null && JassGameNatives.AddUnitType(unit, type);

    public bool UnitRemoveType(UnitLegacy unit, int type) =>
        unit != null && JassGameNatives.RemoveUnitType(unit, type);
}