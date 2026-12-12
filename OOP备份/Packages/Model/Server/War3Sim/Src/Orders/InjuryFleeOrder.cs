using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;



public sealed class InjuryFleeOrder : COrder
{
    public Vec2 Destination { get; }
    public UnitLegacy Threat { get; }
    internal readonly COrder _resume;
    internal MovementExecution _move;

    public InjuryFleeOrder(Vec2 destination, COrder resume, UnitLegacy threat)
    {
        Destination = destination;
        Threat = threat;
        _resume = resume;
    }

    public override string ToString() => $"受伤撤离->{Destination}";
}
