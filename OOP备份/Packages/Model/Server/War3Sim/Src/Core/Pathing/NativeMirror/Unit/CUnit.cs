using System;
namespace ET.StandalonePathing.Unit;

#nullable enable

using System.Collections.Generic;
using ET.StandalonePathing.Abilities;

// FUN_6f643580：CUnit ctor 行为面（FA-CU3；只收 ctor 可见字段，agent 区 +0x20.. 由装配体管）


public partial class CUnit : CAgentWar3
{
    public override uint VtableVa => 0x6fa4a704;   // CSelectable::vftable → CUnit::vftable

    public uint Field44, Field48;                   // +0x44/+0x48 = DAT_6fa4a100 ×2（FA-U-CU2）
    public AgentTimer Timer68 = new();     // +0x68（dword 0x1a）
    public AgentTimer Timer7c = new();     // +0x7c（dword 0x1f）
    public AgentTimer Timer180 = new();    // +0x180（dword 0x60）
    public int ActiveTaskOwner174 = -1, ActiveTaskOwner178 = -1; // 活动任务代理身份对；ctor = -1
    public uint Flags280;                          // 6f660a00 bit 0x40 条件效果
    public int ActionState194;                     // 67a7a0: action task +34.

    public NativeListHead ListOrders = NativeListHead.Empty;      // +0x19c（FA-OR4：等待订单句柄对+计数）
    public NativeListHead ListA8 = NativeListHead.Empty;          // +0x1a8（身份对 FA-U-OR3）
    public NativeListHead ListAbilities = NativeListHead.Empty;   // +0x1dc（FA-U-OR4）
    public NativeListHead List250 = NativeListHead.Empty;         // +0x250（FA-U-OR4）
    public NativeListHead List304 = NativeListHead.Empty;         // +0x304（FA-U-OR4）

    public object? Brain34;                         // +0x34 脑区（FUN_6f630c50 懒装配）
    public bool BrainInited38;                      // +0x38

    // 订单域（FA-OR4/FA-OR10；+0x19c 组=等待订单身份句柄对，非链表）
    public int Flag5c;                              // +0x5c（bit8=0x100 订单锁）
    public uint Flags60;                          // +0x60: attack owner binding bit4 gate
    public uint Flags248;                           // +0x248：5ea240 bit2 候选枚举门
    public int CandidateCount200;                   // +0x200：5f3110 候选所属单位的有符号筛选计数
    public int Counter54;                           // +0x54（5dd920 复用额度来源）
    public int CounterEc;                           // +0xec, ctor zero; 64be40(0) increments without further calls.
    public int Field58;                             // +0x58 owner player slot; vt+0xec=668670 直接返回，d0006 订单 +0x28 来源
    public int InFlight198;                         // +0x198（进行中订单计数，EP-34 修正）
    public object? CurrentOrder;                    // 整合层当前订单（C# 面；native 由 +0x198/队列句柄对表达）
    public int Depth1b4;                            // +0x1b4（下单深度计数，上限 500/501）
    public readonly List<global::ET.OpenWC3.COrder> PendingOrders = new();   // 句柄对的 C# 引用面

    public float Scale294 = 1f;                     // +0x294（0x3f800000）
    public float Scale2a4 = 1f;                     // +0x2a4
    public float Scale2b4 = 1f;                     // +0x2b4
    public int Field2dc = 6;                        // +0x2dc

    public int HandleA = -1;                        // +0x240（6f66cea4：无指涉 = -1）
    public int HandleB = -1;                        // +0x244（6f66ceaf）
    public bool HasRequestIdentity => HandleA != -1 && HandleB != -1;
    public int? RequestClass1fc;                    // +0x1fc ← 类型记录 +0x6c；未解析时不合簇

    // FA-CU10：能力缓存槽（native +0x1e8/0x1ec/0x1f0/0x1f4/0x1f8）+ 能力链 C# 面
    public readonly Abilities.AbilityLookup.AbilityCache AbilityCache = new();
    public readonly List<CAbility> Abilities = new();
    public Abilities.AbilityLookupServices? AbilityLookupBackend; // native weak registry, when attached

    // FUN_6f630c50 镜像：懒装配一次（FA-CU4；工厂语义 FA-U-CU3，门=[unit+0x20]!=0）
    public bool EnsureBrain(Func<object> factory)
    {
        if (BrainInited38 || Field20 == 0) return false;
        Brain34 = factory();
        BrainInited38 = true;
        return true;
    }
}
