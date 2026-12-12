using System;
using System.Collections.Generic;
namespace ET.StandalonePathing.Orders;

using Unit;

#nullable enable


[EnableClass]
public sealed class TaskOwner
{
    public uint TagC=0x2b61676c;
    public object? Group2c;
    public int Identity14, Identity18;
    public int Field20;
    public CAgentWar3? CurrentTask54;
    public TaskOwner? Parent30;
    public object? Association40;
    public uint Flags4c;
    public readonly ContextLinkNode Link24;
    public readonly ContextLinkNode ChildrenHead78=new();
    public TaskOwner(){Link24=new(){Owner=this};}
    public IReadOnlyList<TaskOwner> Children78
    {
        get {var result=new List<TaskOwner>();for(var node=ChildrenHead78.Next;node!=null;node=node.Next)if(node.Owner!=null)result.Add(node.Owner);return result;}
    }
}

