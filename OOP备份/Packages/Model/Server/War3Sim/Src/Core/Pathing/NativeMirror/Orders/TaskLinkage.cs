using System;
using System.Collections.Generic;
namespace ET.StandalonePathing.Orders;

using Unit;

#nullable enable

// The object returned by FUN_6f037350 for a task identity. Its +0x14/+0x18
// identity is copied into unit+0x174/+0x178; +0x54 points at the current task.

[EnableClass]
public sealed class TaskOwner
{
    public uint TagC=0x2b61676c;
    public object? Group2c;
    public int Identity14, Identity18;
    public int Field20;
    // Native proxy +0x54 may hold a task, order, or unit. Existing task
    // consumers cast this agent back to CTask after the proxy state gate.
    public CAgentWar3? CurrentTask54;
    public TaskOwner? Parent30;              // FUN_6f10a8d0: task proxy -> unit proxy
    public object? Association40;            // non-null enters FUN_6f10ad60 effects
    public uint Flags4c;
    public readonly ContextLinkNode Link24;
    public readonly ContextLinkNode ChildrenHead78=new();
    public TaskOwner(){Link24=new(){Owner=this};}
    public IReadOnlyList<TaskOwner> Children78
    {
        get {var result=new List<TaskOwner>();for(var node=ChildrenHead78.Next;node!=null;node=node.Next)if(node.Owner!=null)result.Add(node.Owner);return result;}
    }
}

