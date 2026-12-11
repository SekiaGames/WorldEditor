using System;
namespace ET.StandalonePathing.Unit;

#nullable enable

// FUN_6f0434f0 clears the timer's queue node, held reference and bits 1/2.
public struct TimerQueueNode
{
    public uint Flags10;
}

// CAgentTimer 内嵌对象；仅镜像 FUN_6f0434f0 可见的字段与取消行为。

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

// RTTI 基链（all_types.tsv）：TRefCnt←CObserver←CAgent←CAgentWar3←{CWar3Image←CWidget←CSelectable←CUnit | CUnitRefList←CAbility | COrder}
// FUN_6f0212e0：CAgent ctor —— +0x00 vftable / +0x0c,+0x10=-1 / +0x18 引用计数（FA-CU1）
[EnableClass]

public class CAgent
{
    public virtual uint VtableVa => 0x6f950bd0;
    public int FieldC = -1;             // +0x0c（FA-U-CU1）
    public int Field10 = -1;            // +0x10
    public int ReferenceCount4;          // +0x04 retained target/splash reference, distinct from +0x18
    public int RefCount;                // +0x18（ctor +=1 → 1）

    public CAgent() { RefCount = 1; }
}



// FUN_6f021360：CAgentWar3 ctor —— CAgent 基 + +0x20=0（FA-CU2）

public class CAgentWar3 : CAgent
{
    public override uint VtableVa => 0x6f950c4c;
    public int Field20;                 // +0x20（ctor=0）
}
