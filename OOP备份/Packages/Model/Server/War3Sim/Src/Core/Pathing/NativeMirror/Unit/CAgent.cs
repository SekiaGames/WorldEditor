using System;
namespace ET.StandalonePathing.Unit;

#nullable enable

public struct TimerQueueNode
{
    public uint Flags10;
}


public struct AgentTimer
{
    public int Remaining;
    public object? Reference8;
    public TimerQueueNode? ScheduledC;
    public uint Flags10;

    public void Cancel(Action<object>? releaseReference = null)
    {
        if (ScheduledC is { } scheduled)
        {
            scheduled.Flags10 |= 0x10000u;
            ScheduledC = scheduled;
        }
        ScheduledC = null;
        var reference = Reference8;
        if (reference != null) releaseReference?.Invoke(reference);
        Reference8 = null;
        Flags10 &= ~0x6u;
    }
}

[EnableClass]

public class CAgent
{
    public virtual uint VtableVa => 0x6f950bd0;
    public int FieldC = -1;
    public int Field10 = -1;
    public int ReferenceCount4;
    public int RefCount;

    public CAgent() { RefCount = 1; }
}




public class CAgentWar3 : CAgent
{
    public override uint VtableVa => 0x6f950c4c;
    public int Field20;
}
