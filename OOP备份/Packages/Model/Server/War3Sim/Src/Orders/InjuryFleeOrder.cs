using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;

// Game.dll FUN_6f5dec30 的临时受伤逃跑行为。它不是外部 Move 命令，
// 因而保留被打断的 Captain/AttackMove 行为并在撤离完成后恢复。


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
