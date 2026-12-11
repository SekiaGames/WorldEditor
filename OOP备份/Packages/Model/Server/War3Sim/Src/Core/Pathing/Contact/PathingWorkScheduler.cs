﻿using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ET.OpenWC3.Pathing;

// 依据 (2026-09-14 EP24 取证, contracts/EP24_quota_gate.md):
//   ✅ 成员 Route 初始化 700/400，请求 Route 经 115f90 改写为 700/5000
//      (EP575 原版执行)。预算表基址与步长
//      `0x6fbc5ff8 + tier*0x70` 及档位派生 `[CLrPath+0x88]>>16 & 0xf`;
//      `FUN_6f113a60` 每帧无条件调用 = WP10 P9 / EP1 P1。
//   ✅ 配额门 `FUN_6f114a60` 的 used/limit/FIFO 语义 = EP24 §5–§8 (13 条不变量全绿)。
//      16 档 × 4 子表 = 64 槽, 三配置字段由静态构造器 `FUN_6f111e20` 写死,
//      16 档逐字节相同 ⇒ 档位只作"独立预算池"。
//   ✅ `FUN_6f1146f0` 的周期清零 = EP24 §6: `countdown == 0` 时清零并从 `period`
//      重载, 否则自减 ⇒ 每 `period+1` 帧清零一次 (不是每帧)。
//   ✅ EP744: CUnit+0x58 的归属槽值同步写进 CLrPath+0x88 bits16..19;
//      生产调用方传 UnitLegacy.PlayerId & 0xf。分离/占地档仍由 FpLevel 计算。

public enum PathingWorkKind
{
    Coarse,
    Fine,
}

/// <summary>
/// Game.dll CLrPath 的单次搜索计量器。
/// 700/400 是每条路线一次粗搜/细搜的节点上限; FUN_6f115060 是路线自身的 10 tick 节流。
/// 0x6fbc5ff8 + playerSlot*0x70 的档位条目含 4 张子表 (+0x00/+0x1c/+0x38/+0x54),
/// 子表 = (threshold u16, period u16, limit u32, used, countdown, 计数, 头, 尾)。
/// 门 FUN_6f114a60: <c>used &gt; limit</c> 时拒绝并入队; 队列空或队首则放行。
/// used 累计<b>展开节点数</b>, 每 <c>period+1</c> 帧清零 (FUN_6f1146f0) ⇒
/// <b>每个子表在它的窗口内允许展开 limit 个节点, 超限按 FIFO 排队</b> ——
/// 大量单位"分批移动"的来源。调用方按玩家槽号分池。
/// </summary>

[ComponentOf(typeof(Scene))]
public sealed class War3PathingWork : Entity, IAwake
{
    /// <summary>
    /// 席位宿主: 显式取消预约时同步宿主记录的持有位。
    /// 宿主必须同步清掉自己记录的那一级持有位 —— 对应 `0x6f114f50` 调用
    /// `0x6f114df0` 摘链之后的 `0x6f114f7c` `AND dword [ESI+0x88],0xfdffffff`。
    /// </summary>
    public const int MaxNodesPerSearch = 700;
    public const int FineNodesPerSearch = 400;

    // FUN_6f115060, slots 0/1: zero is an ordinary timestamp. A clock
    // rewind (including wrap) rebases the slot and permits this attempt.


    /// <summary>子表数 (每档 4 张: 偏移 0x00/0x1c/0x38/0x54)。</summary>
    internal const int SubTableCount = 4;
    /// <summary>档位数 (0x6fbc5ff8 + tier*0x70, 步长 0x70 = 4 × 0x1c)。</summary>
    const int TierCount = 16;
    /// <summary>子表 2 = 成员细搜 400；请求细搜 5000 按 bit26 选子表 0/1。</summary>
    internal const int FineSubTable = 2;
    internal const int RequestFineSubTable = 0;
    /// <summary>子表 3 = 粗搜门 (IN_B `FUN_6f1135e0` 先 OR bit25 ⇒ 恒落此)。</summary>
    internal const int CoarseSubTable = 3;

    /// <summary>
    /// 静态构造器 `FUN_6f111e20` 的 12 个实参 (16 档逐字节相同):
    /// (threshold, period, limit)。请求预算 5000 按对象锚点 bit26 选子表 0/1，
    /// 池的 threshold 不替换路线自身的单次搜索上限。
    /// </summary>
    [StaticField]
    static readonly (int Threshold, int Period, int Limit)[] SubTables =
    {
        (5000, 3, 800),     // +0x00
        (2000, 2, 300),     // +0x1c
        (400, 2, 900),      // +0x38 ← 细搜
        (700, 1, 1100),     // +0x54 ← 粗搜
    };

    /// <summary>
    /// `0x6fbc5ff8 + fpLevel*0x70` 的单个档位条目 (4 张子表)。字段名对齐原生 layout。
    /// </summary>
    internal struct Tier
    {
        public readonly SubTable[] Slots;

        public Tier()
        {
            Slots = new SubTable[SubTableCount];
            for (int i = 0; i < SubTableCount; i++)
                Slots[i] = new SubTable(SubTables[i].Period, SubTables[i].Limit);
        }
    }
    internal struct SubTable
    {
        public readonly int Period;                  // +0x02 (u16, 静态构造)
        public readonly int Limit;                   // +0x04 (u32, 静态构造)
        public int Used;                             // +0x08
        public int Countdown;                        // +0x0c
        // 原生 +0x8c/+0x90 是侵入式双向链表 (FUN_6f114df0 可摘任意节点),
        // Queue<object> 只能出队首 ⇒ 换链表。
        // +0x10 计数; +0x18 = 首个入队者 (FUN_6f1125f0 插此端, 其 prev 置 -1),
        // +0x14 = 最后一个入队者 (FUN_6f114df0 在 next==-1 时改写此端) ⇒ 队首 = 最早入队。
        public readonly LinkedList<object> Waiters;

        public SubTable(int period, int limit)
        {
            Period = period;
            Limit = limit;
            Waiters = new LinkedList<object>();
        }
    }

    internal readonly Dictionary<int, Tier> _tiers = new();

    // 原生 CLrPath+0x8c/+0x90 是**单对**侵入式链 ⇒ 一个 owner 同一时刻只能在一个子表队列里。
    internal readonly Dictionary<object, LinkedListNode<object>> _queuedIn = new();
    // Historical bookkeeping must not keep retired routes and their units alive.
    // Waiting queues and the current search retain owners only while in use.
    internal readonly ConditionalWeakTable<object, PathingOwnerHistory> _ownerHistory = new();
    internal int _enqueuedEverCount;

    // Controlled replay only; production keeps the existing tier policy.

    internal object _currentOwner;
    internal int _currentFpLevel;
    internal int _currentSubTable;
    internal bool _currentQuotaGated;
    internal int _expandedNodes;
    internal int _currentSearchBudget;
    internal int _frameSeq;

    public bool MetricsEnabled { get; set; }

    /// <summary>
    /// FUN_6f114a60 全局配额门开关。原生<b>恒开</b> —— 只用本开关在差异 1/2
    /// (双重 swept-AABB 硬拒绝 → UnitBlocked → 每帧重寻, 见 S6 差异表) 拆除期间
    /// 做 A/B, 设 `OPENWC3_QUOTA_GATE=0` 关闭。生产语义 = 开。
    /// </summary>
    [StaticField]
    public static bool DefaultQuotaGateEnabled { get; } =
        Environment.GetEnvironmentVariable("OPENWC3_QUOTA_GATE") != "0";
    public bool QuotaGateEnabled { get; set; } = DefaultQuotaGateEnabled;

    public bool Active { get; internal set; }
    public int ExpandedNodesThisTick => _expandedNodes;
    public int CurrentSearchBudget => _currentSearchBudget;

    internal const int IdleHeadFrames = 120;
    // Native coarse tail compares the charged subtable total (+8), not just
    // this search's node count. Read after CompleteSearch.
    internal int CompletedSearchQuotaUsed => Active && _currentQuotaGated
        ? this.GetSubTable(_currentFpLevel, _currentSubTable).Used : 0;
    public int SearchesThisTick { get; internal set; }
    public int PeakExpandedNodesPerTick { get; internal set; }
    public int PeakSearchesPerTick { get; internal set; }
    /// <summary>诊断: 本 tick 因配额门被拒的搜索次数。</summary>
    public int RefusedThisTick { get; internal set; }
    /// <summary>诊断: 本 tick 成功取得配额(或免门)的搜索次数。</summary>
    public int GrantedThisTick { get; internal set; }
    /// <summary>诊断: 曾入过队的 owner 总数 (检出对象换代留下的僵尸)。</summary>
    public int EnqueuedEver => _enqueuedEverCount;
    /// <summary>诊断: 当前所有子表等待者总数。</summary>
    public int WaitingTotal
    {
        get
        {
            int n = 0;
            foreach (Tier t in _tiers.Values)
                foreach (SubTable s in t.Slots) n += s.Waiters.Count;
            return n;
        }
    }
    /// <summary>诊断: 本 tick 各 fpLevel 档的等待队列长度。</summary>
    public IEnumerable<(int FpLevel, int Waiting)> WaitingGroups
    {
        get
        {
            foreach (KeyValuePair<int, Tier> pair in _tiers)
            {
                int waiting = 0;
                foreach (SubTable sub in pair.Value.Slots) waiting += sub.Waiters.Count;
                if (waiting > 0) yield return (pair.Key, waiting);
            }
        }
    }





    /// <summary>诊断: 本帧队首自己没来请求(整表被冻)的拒签数。</summary>
    public int RefusedHeadSilent { get; internal set; }
    /// <summary>诊断: 本帧队首来请求了却仍被拒的数目(应为 0)。</summary>
    public int RefusedHeadAsking { get; internal set; }
    /// <summary>诊断: 本帧"已在别的子表排队"的跨表请求被拒数。</summary>
    public int RefusedCrossTable { get; internal set; }

    /// <summary>诊断: 各档 4 子表的 (used/limit, countdown, 等待数)。</summary>


    /// <summary>诊断: 所有"队首已 minIdle 帧没来请求"的子表 (整表被冻的现场)。</summary>


    /// <summary>诊断: owner 在某子表队列里的位置与队首"没来请求"的帧数。</summary>




    /// <summary>FUN_6f1146f0: countdown 归零时 used 清零并从 period 重载, 否则自减。</summary>




    /// <summary>FUN_6f114a60 逐指令对照 (EP24 §5)。</summary>


    internal string LastAdmissionReason { get; set; } = "not-gated";

    // FUN_6f114df0: 侵入式双向链表的中段摘除 (头 +0x14 / 尾 +0x18 用 -1 哨兵),
    // 原生**无队首前置判定** —— 头判据属于门 FUN_6f114a60 第 4 条, 不在这。


 // 114110: Route+88 bit26.





    /// <summary>
    /// `0x6f114f50` 的"只摘链"语义: 把 owner 从它当前所在的子表队列里摘掉 ——
    /// <b>不放行、不计 granted、不写任何搜索状态</b>。调用点 = Acc 入口过完节流之后的
    /// `0x6f1133bb`(E-A): 去问 Acc/层级级就把 Sys/局部级的席位交还。
    /// </summary>




}

[EnableClass]
internal sealed class PathingOwnerHistory
{
    public int LastAttemptFrame;
    public int? DiagnosticPoolTier;
    public bool Enqueued;
}

public static class War3PathingWorkAwakeSystem
{
    public static void Awake(this War3PathingWork self)
    {
        for (int tier = 0; tier < 16; tier++) self._tiers.Add(tier, new War3PathingWork.Tier());
    }

    internal static void Enqueue(this War3PathingWork self, War3PathingWork.SubTable sub, object owner)
    {
        if (self._queuedIn.TryGetValue(owner, out LinkedListNode<object> old)) self.Dequeue(old);
        self._queuedIn[owner] = sub.Waiters.AddLast(owner);
        PathingOwnerHistory history = self._ownerHistory.GetValue(owner, static _ => new PathingOwnerHistory());
        if (!history.Enqueued)
        {
            history.Enqueued = true;
            self._enqueuedEverCount++;
        }
    }
}
