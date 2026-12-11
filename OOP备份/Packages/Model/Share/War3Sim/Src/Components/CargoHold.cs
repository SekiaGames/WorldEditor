using System.Collections.Generic;

namespace ET.OpenWC3;

[ComponentOf(typeof(Unit))]

public sealed class UnitCargoHoldData : Entity, IAwake
{
    public UnitLegacy Carrier;
    public int Capacity;
    public float LoadRadius;
    public float LoadRange;
    public float UnloadInterval;
    public TargetFlags AllowedTargets;
    public bool Releasing;
    public Vec2 Drop;
    public float Remaining;
    public readonly List<UnitLegacy> Passengers = new();
    public readonly List<UnitLegacy> Pending = new();
    public readonly List<UnitLegacy> Unloading = new();
    public readonly UnitLegacy[] PickupSlots = new UnitLegacy[10];
    public readonly Dictionary<UnitLegacy, int> Costs = new();
    public readonly HashSet<UnitLegacy> ResumeHarvest = new();
    public readonly Dictionary<UnitLegacy, (Vec2 Ship, Vec2 Shore)> Rendezvous = new();
}

public sealed class UnitCargoHoldDataAwakeSystem : AwakeSystem<UnitCargoHoldData>
{
    protected override void Awake(UnitCargoHoldData self)
    {
    }
}
