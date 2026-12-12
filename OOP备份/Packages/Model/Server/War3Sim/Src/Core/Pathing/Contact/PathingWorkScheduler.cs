﻿using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ET.OpenWC3.Pathing;


public enum PathingWorkKind
{
    Coarse,
    Fine,
}


[ComponentOf(typeof(Scene))]
public sealed class War3PathingWork : Entity, IAwake
{
    public const int MaxNodesPerSearch = 700;
    public const int FineNodesPerSearch = 400;



    /// <summary>子表数 (每档 4 张: 偏移 0x00/0x1c/0x38/0x54)。</summary>
    internal const int SubTableCount = 4;
    /// <summary>档位数 (0x6fbc5ff8 + tier*0x70, 步长 0x70 = 4 × 0x1c)。</summary>
    const int TierCount = 16;
    /// <summary>子表 2 = 成员细搜 400；请求细搜 5000 按 bit26 选子表 0/1。</summary>
    internal const int FineSubTable = 2;
    internal const int RequestFineSubTable = 0;
    internal const int CoarseSubTable = 3;

    [StaticField]
    static readonly (int Threshold, int Period, int Limit)[] SubTables =
    {
        (5000, 3, 800),
        (2000, 2, 300),
        (400, 2, 900),
        (700, 1, 1100),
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
        public readonly int Period;
        public readonly int Limit;
        public int Used;
        public int Countdown;
        public readonly LinkedList<object> Waiters;

        public SubTable(int period, int limit)
        {
            Period = period;
            Limit = limit;
            Waiters = new LinkedList<object>();
        }
    }

    internal readonly Dictionary<int, Tier> _tiers = new();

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










    internal string LastAdmissionReason { get; set; } = "not-gated";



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
