using System;
namespace ET.StandalonePathing.Execution;

[ET.EnableClass]
public sealed class NativeRelationClockTimer
{
    internal NativeRelationClockTimer(float coordinate, float repeatDelay, bool recurring, uint serial,
        Action callback)
    {
        Coordinate = coordinate;
        RepeatDelay = repeatDelay;
        Recurring = recurring;
        Serial = serial;
        Callback = callback;
    }

    public float Coordinate { get; internal set; }
    public float RepeatDelay { get; }
    public bool Recurring { get; internal set; }
    public uint Serial { get; }
    internal Action Callback { get; }
    internal Action? Dispatching { get; set; }
    internal Action? Rearmed { get; set; }
    internal Action? Retired { get; set; }
    public bool Released { get; private set; }
    public void Release() => Released = true;
}
