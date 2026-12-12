using System;
namespace ET.StandalonePathing.Unit;

#nullable enable

using System.Collections.Generic;
using ET.StandalonePathing.Abilities;



[ET.EnableClass]
public partial class CUnit
{
    public int FieldC = -1;
    public int Field10 = -1;
    public int ReferenceCount4;
    public int RefCount = 1;
    public int Field20;

    public virtual uint VtableVa => 0x6fa4a704;   // CSelectable::vftable → CUnit::vftable

    public uint Field44, Field48;
    public AgentTimer Timer68 = new();
    public AgentTimer Timer7c = new();
    public AgentTimer Timer180 = new();
    public int ActiveTaskOwner174 = -1, ActiveTaskOwner178 = -1; // 活动任务代理身份对；ctor = -1
    public uint Flags280;                          // 6f660a00 bit 0x40 条件效果
    public int ActionState194;                     // 67a7a0: action task +34.

    public NativeListHead ListOrders = NativeListHead.Empty;
    public NativeListHead ListA8 = NativeListHead.Empty;
    public NativeListHead ListAbilities = NativeListHead.Empty;
    public NativeListHead List250 = NativeListHead.Empty;
    public NativeListHead List304 = NativeListHead.Empty;

    public object? Brain34;
    public bool BrainInited38;

    public int Flag5c;
    public uint Flags60;
    public uint Flags248;
    public int CandidateCount200;
    public int Counter54;
    public int CounterEc;
    public int Field58;
    public int InFlight198;
    public object? CurrentOrder;
    public int Depth1b4;
    public readonly List<global::ET.OpenWC3.COrder> PendingOrders = new();   // 句柄对的 C# 引用面

    public float Scale294 = 1f;
    public float Scale2a4 = 1f;
    public float Scale2b4 = 1f;
    public int Field2dc = 6;

    public int HandleA = -1;
    public int HandleB = -1;
    public bool HasRequestIdentity => HandleA != -1 && HandleB != -1;
    public int? RequestClass1fc;

    public readonly Abilities.AbilityLookup.AbilityCache AbilityCache = new();
    public readonly List<CAbility> Abilities = new();
    public Abilities.AbilityLookupServices? AbilityLookupBackend; // native weak registry, when attached

    public bool EnsureBrain(Func<object> factory)
    {
        if (BrainInited38 || Field20 == 0) return false;
        Brain34 = factory();
        BrainInited38 = true;
        return true;
    }
}
