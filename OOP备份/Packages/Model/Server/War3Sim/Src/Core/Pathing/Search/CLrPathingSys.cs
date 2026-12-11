﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Pathing;

// 粗路径 A* (对标 NIpse::CLrPathingSys):
//   主循环 FUN_6f0f6c20 (预算 700), 松弛 FUN_6f0f6cc0, 启发 FUN_6f0f5030,
//   8 邻域 FUN_6f0f7ec0 (直 15 / 斜 21), F 快照懒删除, 允许重开 closed,
//   footprint 4 档禁止穿角, closestNode 部分路径回退。
// 障碍三层查询委托 CProximityMap (静态地形 + 建筑 overlay + 动态 Presence 链)。

[EnableClass]
public sealed class CLrPathingSys
{
    readonly CProximityMap _map;
    readonly int _width, _height;
    readonly int[] _nodeIndex;       // cell -> 本次搜索的节点索引
    readonly uint[] _nodeIndexStamp; // cell -> 节点索引所属搜索代次
    uint _searchStamp;
    // 环掩码的每搜索阻挡 memo (戳记 = _searchStamp, 相邻节点环大量重叠)。
    byte[] _ringMemo;
    int[] _ringMemoStamp;
    readonly PathNode[] _nodes;      // 节点表 (容量 = 格数)
    int _nodeCount;
    readonly CPriorityQSlim _open = new();
    readonly List<int> _reconstructNodes = new(64);
    // Route points for searches that pass no caller buffer (see PrepareResultBuffer).
    // Also lent to the fine accelerator of the same mover: both searches run
    // sequentially, and the fine route is consumed before the next search starts.
    List<Vec2> _resultBuffer;
    internal List<Vec2> ResultBuffer => _resultBuffer ??= new List<Vec2>(64);

    // 方向 (对标 ranges.c:4072-4094): 0上左 1上 2上右 3左 4右 5下左 6下 7下右
    [StaticField]
    static readonly int[] DX = { -1, 0, 1, -1, 1, -1, 0, 1 };
    [StaticField]
    static readonly int[] DY = { -1, -1, -1, 0, 0, 1, 1, 1 };
    [StaticField]
    static readonly int[] Cost = { 21, 15, 21, 15, 15, 21, 15, 21 };
    [StaticField]
    static readonly string[] DIR_NAMES =
        { "NW", "N", "NE", "W", "E", "SW", "S", "SE" };
    const int Straight = 15, Diagonal = 21;

    // EP-Y10 出处：CLrPath ctor 6f11204a `MOV [esi+0x84],0x19002bc` 小端 ⇒ [+0x84]=0x2bc=700
    // （粗搜预算，经 6f1135e0 → 6f0f74b0 param_4 → 粗引擎 [+0x68]）；邻字 [+0x86]=0x190=400 = 细搜。
    public const int DefaultBudget = 700;   // 0x2bc

    struct PathNode
    {
        public int X, Y;
        public int State;                   // -1 未访问, -2 open, -3 closed
        public int G, H;
        public int Parent;
        public byte IncomingConnectorId;
    }

    int _startNode, _goalNode, _closestNode;
    uint _bestDistSq;
    int _startX, _startY, _goalX, _goalY;
    int _iter;
    int _searchFootprintTier,_searchRing,_searchSpan;
    UnitLegacy _contactTarget;      // 环扫触及它即算抵达 (攻击目标)
    CPathingFootprint _pathingTarget; // 建筑/树木 PathTex 接触目标
    IReadOnlySet<UnitLegacy> _forceOccupancy;  // 物理接触者: 无视 moving 强制占用
    bool _contactHit;
    int _contactNode;
    // Diagnostic: the exact ring mask the live start expansion consumed. The
    // post-search trace recomputes its own mask, so a predicate that changes
    // between the search and the trace can make the two disagree silently.
    uint _liveStartMask;
    // Diagnostic counters for the start-cell failure mode.
    // Diagnostic: Relax outcome split. A node whose State is already set takes
    // neither the discovery branch (which updates _closestNode) nor, when its
    // stored G is already minimal, the reopen branch.
    // Diagnostic: what the first expansion of the start cell decided, per
    // direction, with the destination cell and the arc it tested.
    Vec2 _startPoint;
    Vec2 _goalPoint;   // 原始目标点 (重建 goal 端整拷用, WP11 P3)
    float _goalRadius;

    public CLrPathingSys(CProximityMap map)
    {
        _map = map;
        _width = map.Width;
        _height = map.Height;
        _nodeIndex = new int[_width * _height];
        _nodeIndexStamp = new uint[_width * _height];
        _nodes = new PathNode[_width * _height];
        _ringMemo = new byte[_width * _height];
        _ringMemoStamp = new int[_width * _height];
    }

    public CProximityMap Map => _map;
    public bool MetricsEnabled { get; set; }
    // 每搜索展开节点数 2 的幂分桶直方图 + 每桶累计墙钟 (性能剖析用)。
    public readonly long[] IterHistogram = Array.Empty<long>();
    public readonly long[] IterTicks = Array.Empty<long>();
    public long SearchCount { get; private set; }
    // 诊断计数: 粗搜调用次数与结果分布 (不参与逻辑, 仅供 A/B 前后工作量对比)。
    // 调用者可用 BeginCoarseLedgerSite 标记发起方, 以便判断重复搜索来自哪里。
    public long CoarseSearchCalls { get; private set; }
    public long CoarseSearchesReached, CoarseSearchesPartial;
    public long CoarseExpandedNodesTotal, CoarseExpandedNodesMax;
    public long CoarseTrivialSameCell;
    public readonly long[] CoarseCallsBySite=Array.Empty<long>();
    public readonly long[] CoarseExpandedBySite=Array.Empty<long>();
    public readonly long[] CoarseCallsByIterBucket=Array.Empty<long>();
    int _coarseLedgerSite=2; // 0=normal contact, 1=reroute, 2=other callers.
    internal int BeginCoarseLedgerSite(int site)
    {
        return 0;
    }
    internal static int CoarseIterBucket(int iter)
    {
        if(iter<=0)return 0;
        int bucket=1;while(iter>1&&bucket<11){iter>>=1;bucket++;}return bucket;
    }
    public void ResetCoarseLedger()
    {
    }
    PathResult RecordCoarseResult(PathResult result)
    {
        return result;
    }
    public long ExpandedNodeCount { get; private set; }
    public long SearchTimestampTicks { get; private set; }
    public int MaxExpandedNodes { get; private set; }
    public long BudgetExhaustionCount { get; private set; }
    readonly Dictionary<int,long> _searchesByUnit=new();
    readonly Dictionary<int,long> _budgetHitsByUnit=new();
    public long SearchCountFor(UnitLegacy unit)=>unit==null?0:
        _searchesByUnit.GetValueOrDefault(unit.SimulationId);
    public long BudgetExhaustionCountFor(UnitLegacy unit)=>unit==null?0:
        _budgetHitsByUnit.GetValueOrDefault(unit.SimulationId);

    public void ResetMetrics()
    {
        SearchCount = 0;
        ExpandedNodeCount = 0;
        SearchTimestampTicks = 0;
        MaxExpandedNodes = 0;
        BudgetExhaustionCount = 0;
        _searchesByUnit.Clear();
        _budgetHitsByUnit.Clear();
    }

    // contactTarget: 环扫触及该单位的 Presence 即视为抵达 (对标 FUN_6f0f6c20:2891 的
    // 第二个成功出口 + FUN_6f0f5100:1638 的标志写入点)。攻击追击必须传, 否则 A* 只认
    // 目标圆心那一格, 圆心被目标自己和先到的攻击者占住时后到者永远判"不可达"。
    public PathResult FindPath(Vec2 start, Vec2 goal, MovementType mt,
        float collisionSize, UnitLegacy self, int budget = DefaultBudget, IReadOnlySet<UnitLegacy> ignore = null,
        UnitLegacy contactTarget = null, CPathingFootprint pathingTarget = null,
        bool physicalContactEdge = false, IReadOnlySet<UnitLegacy> forceOccupancy = null,
        float goalRadius = 0f, List<Vec2> resultBuffer = null)
    {
        
        try
        {
        _contactTarget = contactTarget;
        _forceOccupancy = forceOccupancy;
        _pathingTarget = pathingTarget;
        _startPoint = start;
        _goalPoint = goal;
        
        _goalRadius = MathF.Max(0f, goalRadius);
        _searchFootprintTier=Footprint.FpLevel(collisionSize);
        (_searchRing,_searchSpan)=TierRings[_searchFootprintTier];
        _contactHit = false;
        _contactNode=-1;
        _nodeCount = 0;
        if(++_searchStamp==0)
        {
            Array.Clear(_nodeIndexStamp);
            _searchStamp=1;
        }
        _open.Clear();
        _iter = 0;
        _map.NewJob();

        _startX = Math.Clamp(_map.CellX(start.X), 0, _width - 1);
        _startY = Math.Clamp(_map.CellY(start.Y), 0, _height - 1);
        // 0f7ec0 always consumes the tier's 0f5460 ring, including at the
        // start node. A continuous collision bypass can repeatedly admit an
        // edge that native 112890 then rejects (EP770 captured side cell).
        _liveStartMask=0;
        _goalX = Math.Clamp(_map.CellX(goal.X), 0, _width - 1);
        _goalY = Math.Clamp(_map.CellY(goal.Y), 0, _height - 1);
        _startNode = GetOrCreateNode(_startX, _startY);
        _goalNode = GetOrCreateNode(_goalX, _goalY);
        // 原版 0f74b0 在搜索前就判起终点同格并直接成功返回 (0f4500/0f4d50 把命令目标写进容器)，
        // 0f4860 的 0f74b0==1 → 0f4500 分支只是在容器层重复一次同样的检查。
        // 同格也是一次成功搜索; 下面统一登记结果, 不重复登记调用。
        if (_startNode == _goalNode)
        {
            // 0f4860 -> 0f4500/0f4d50/0f7300 copies the goal into the
            // caller's route container. Never expose engine scratch here.
            var points=resultBuffer??new List<Vec2>(1);
            points.Clear();
            points.Add(goal);
            return RecordCoarseResult(new PathResult(points, true, 0, false));
        }

        ref var sn = ref _nodes[_startNode];
        sn.G = 0;
        sn.H = Heuristic(_startX, _startY, _goalX, _goalY);
        sn.State = -2;
        _closestNode = _startNode;
        _bestDistSq = DistSq(_startX, _startY, _goalX, _goalY);
        PushOpen(_startNode);

        while (_open.Count > 0 && _iter < budget)
        {
            _iter++;
            CPriorityQSlim.Entry openNode = _open.Dequeue();
            int nodeIdx = openNode.Node;
            ref var n = ref _nodes[nodeIdx];
            // Each requeue strictly lowers G, with H fixed after discovery.
            // Thus F identifies the live entry just as the former generation did.
            // Keep _iter++ before this check: stale pops still consume budget
            // (6f0f6c20), and the heap keeps native equal-priority ordering.
            if ((uint)(n.G + n.H) != openNode.F) continue;
            if (n.State == -3) continue;              // 已关闭 (可能多次入堆)
            if (_goalRadius > 0f)
            {
                Vec2 candidate = new(_map.WorldX(n.X), _map.WorldY(n.Y));
                if (Vec2.Dist(candidate, _goalPoint) <= _goalRadius
                    && !_map.IsFootprintBlocked(n.X, n.Y, mt, collisionSize, self, ignore))
                {
                    var route = Reconstruct(nodeIdx, true, budget, snapToGoal: false,resultBuffer:resultBuffer);
                    if (route.Points.Count == 1 && Vec2.Dist(_startPoint, candidate) > .001f)
                        route.Points.Add(candidate);
                    return RecordCoarseResult(route);
                }
            }
            if (nodeIdx == _goalNode)
            {
                return RecordCoarseResult(Reconstruct(nodeIdx, true, budget,resultBuffer:resultBuffer));
            }
            // 腿① (WP12 P9 / FUN_6f0f7ec0): 邻域展开 + 8 边松弛。
            // 原生在此之后才挂 closed —— 顺序不可换 (先松弛后挂 closed)。
            Expand8(nodeIdx, mt, collisionSize, self, ignore);
            // 触及目标: 以当前节点成功返回, 且不把末点吸附到 goal (终点就是接触环上这一格)
            if (_contactHit)
            {
                return RecordCoarseResult(Reconstruct(_contactNode>=0?_contactNode:nodeIdx,
                    true,budget,snapToGoal:false,resultBuffer:resultBuffer));
            }
            // 连接器边 (typed edge) 只属细搜: 格记录的连接点下标字节
            // (CLrCellNode+0x20) 在全 dump 集里的唯一读者是细搜展开分派
            // 0x6f110725, 粗搜核无读者 (WP10 P6)。原实现在粗搜也挂了这条边,
            // 属自创, 已按 RE 移除 (对照矩阵 §8)。
            // 腿② (WP12 P9 / FUN_6f0f4350): 松弛之后才把本节点挂进 closed list
            // (挂链 + version++); 命中返回的分支不挂 closed。
            n.State = -3;
        }
        bool exhausted = _iter >= budget;
        
        return RecordCoarseResult(Reconstruct(_closestNode, false, budget, exhausted,resultBuffer:resultBuffer));
        }
        finally
        {
            _contactTarget = null;
            _pathingTarget = null;
            _forceOccupancy = null;
            
        }
    }

    void RecordUnitSearch(UnitLegacy unit,bool budgetExhausted)
    {
        if(unit==null)return;
        int id=unit.SimulationId;
        _searchesByUnit[id]=_searchesByUnit.GetValueOrDefault(id)+1;
        if(budgetExhausted)
            _budgetHitsByUnit[id]=_budgetHitsByUnit.GetValueOrDefault(id)+1;
    }

    // 粗搜邻域生成器档 = FpLevel(collisionSize): 档输入是 CLrPath+0xb4
    // (以格为单位的占用尺寸标量), 三阈值阶梯 0.5/1.0/1.5 写 Sys+0xa0
    // (FUN_6f0f74b0 @0x6f0f759c..75e0), 由 FUN_6f0f7ec0 的跳表分派四个生成器。
    // EP58 否证了旧注释「唯二写者都写 0.0f ⇒ 档恒 0」: 运行时写者还有
    // FUN_6f115330 (体 = `*dst = *src`), 其三调用点 0x6f11c421 / 0x6f116470 /
    // 0x6f1195dd 分别写 [mover+0x90] 与「成员集合 [member+0x90] 的 max」
    // (FUN_6f119090), 无一为常量零。该宿主几何字段全以格为单位
    // (+0xb0 到达半径 = 0.8f 格), 故 +0x90 = collisionSize/32, 档 = FpLevel。
    // 注意: 这与细搜的 2bit 位移/步长档 (CLrPath+0x88 位 30-31) 是**两回事**。

    void Expand8(int idx, MovementType mt, float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore)
    {
        ref var n = ref _nodes[idx];
        int tier=_searchFootprintTier;
        int ring=_searchRing,span=_searchSpan;
        // FUN_6f0f5460 produces one obstruction ring for the current node;
        // all eight directional helpers consume different masks from that same
        // ring. Rebuilding the identical ring once per direction multiplied the
        // hottest coarse-search query by eight on large team maps.
        uint blockMask=_map.BlockMaskRing(n.X,n.Y,ring,span,mt,self,ignore,
            _forceOccupancy,_ringMemo,_ringMemoStamp,(int)_searchStamp);
        if(n.X==_startX&&n.Y==_startY)_liveStartMask=blockMask;
        if (_contactTarget != null
            && _map.ContactRecordInRing(n.X,n.Y,ring,span,mt,_contactTarget,
                self,ignore,_forceOccupancy))
        {
            _contactHit = true;
            _contactNode = idx; // 0f6c20 returns the current node on Sys+0xcc.
            return;
        }
        if (_pathingTarget != null
            && _map.PathTexRecordInRing(n.X,n.Y,ring,span,mt,_pathingTarget,self))
        {
            _contactHit=true;
            _contactNode=idx;
            return;
        }
        for (int dir = 0; dir < 8; dir++)
        {
            int nx = n.X + DX[dir], ny = n.Y + DY[dir];
            bool open = IsNeighborPathable(nx,ny,dir,tier,blockMask);
            if (!open) continue;
            int nbIdx = GetOrCreateNode(nx, ny);
            if (nbIdx < 0) continue;
            int beforeBest = (int)_bestDistSq;
            Relax(nbIdx, idx, Cost[dir]);
            
        }
    }

    // 邻域合法性 (严格对标 FUN_6f0f7ff0..FUN_6f0f8370 分档弧段判定):
    // FUN_6f0f5460 以当前格为中心顺时针走一圈间隙方环, 每档 footprint 取
    // 移动方向的前沿弧段; 弧段全清才放行, 站位格本身不做整块 footprint 校验。
    // 四档 (offset,side) 由 wrapper 立即数读出 (WP5 P2 / WP12 P5), 单位 = 查询栅格的格:
    //   tier0 ring1 span3 (FUN_6f0f7ff0)   tier1 ring2 span4 (FUN_6f0f8110)
    //   tier2 ring2 span5 (FUN_6f0f8240)   tier3 ring3 span6 (FUN_6f0f8370)
    // 弧段位序 bit0..7 = NW,N,NE,E,SE,S,SW,W (WP4 P3/P4 实测 8 掩码)。
    // 四行均可达 (EP58): 档 = FpLevel(collisionSize), 16 世界单位(0.5 格)的步兵落 tier1。
    // 方向序: 0NW 1N 2NE 3W 4E 5SW 6S 7SE。
    [StaticField]
    static readonly uint[] TierArcMasks = {
        0x83,   0x02,   0x0e,   0x80,   0x08,   0xe0,   0x20,   0x38,     // tier0
        0xc07,  0x006,  0x03e,  0xc00,  0x030,  0xf80,  0x180,  0x1f0,   // tier1
        0xe00f, 0x000e, 0x00fe, 0xe000, 0x00e0, 0xfe00, 0x0e00, 0x0fe0,  // tier2
        0xf001f,0x0001e,0x003fe,0xf0000,0x003c0,0xff800,0x07800,0x07fc0, // tier3
    };
    [StaticField]
    static readonly (int Ring, int Span)[] TierRings = { (1,3), (2,4), (2,5), (3,6) };

    // A search can return only its start after either one expansion or a full
    // budget. Record both the start ring and the explored area so the two
    // failure modes can be distinguished without changing search behavior.
    void TraceStartNoProgress(UnitLegacy self, MovementType mt, float collisionSize,
        IReadOnlySet<UnitLegacy> ignore)
    {
        int tier = Footprint.FpLevel(collisionSize);
        (int ring, int span) = TierRings[tier];
        uint blocked = _map.BlockMaskRing(_startX, _startY, ring, span,
            mt, self, ignore, _forceOccupancy);
        uint staticBlocked = 0, bit = 1;
        int left = _startX - ring, top = _startY - ring;
        int right = left + span - 1, bottom = top + span - 1;
        void StaticCell(int x, int y)
        {
            if (!_map.IsStaticPathable(x, y, mt,self)) staticBlocked |= bit;
            bit <<= 1;
        }
        for (int x = left; x <= right; x++) StaticCell(x, top);
        for (int y = top + 1; y <= bottom; y++) StaticCell(right, y);
        for (int x = right - 1; x >= left; x--) StaticCell(x, bottom);
        for (int y = bottom - 1; y >= top + 1; y--) StaticCell(left, y);
        uint freeDirections = 0, staticFreeDirections = 0, actualDirections = 0;
        for (int dir = 0; dir < 8; dir++)
        {
            uint arc = TierArcMasks[tier * 8 + dir];
            if ((blocked & arc) == 0) freeDirections |= 1u << dir;
            if ((staticBlocked & arc) == 0) staticFreeDirections |= 1u << dir;
            if (IsNeighborPathable(_startX + DX[dir],_startY + DY[dir],dir,tier,blocked))
                actualDirections |= 1u << dir;
        }
        int minX = _startX, maxX = _startX, minY = _startY, maxY = _startY;
        int closerThanStart = 0;
        int within2 = 0, within5 = 0, within10 = 0, bestSeen = int.MaxValue;
        int startD2 = (int)DistSq(_startX, _startY, _goalX, _goalY);
        for (int i = 0; i < _nodeCount; i++)
        {
            ref PathNode node = ref _nodes[i];
            if (node.State == -1) continue; // the goal record is allocated before exploration
            minX = Math.Min(minX, node.X);
            maxX = Math.Max(maxX, node.X);
            minY = Math.Min(minY, node.Y);
            maxY = Math.Max(maxY, node.Y);
            int d2 = (int)DistSq(node.X, node.Y, _goalX, _goalY);
            if (d2 < startD2) closerThanStart++;
            if (d2 < bestSeen) bestSeen = d2;
            if (d2 <= 4) within2++;
            else if (d2 <= 25) within5++;
            else if (d2 <= 100) within10++;
        }
        IReadOnlyList<UnitLegacy> blockers = _map.BlockingUnitsInRing(_startX, _startY,
            ring, span, mt, self, ignore, _forceOccupancy);
        // Per-cell identity for the start ring: the blocked bit index alone
        // cannot say which occupant produced it once Presence is wider than the
        // unit's own cell. Reports raw chain contents only (IsBlockedCore, no
        // job-cache writes), so it cannot perturb a later search.
        var ringCells = new List<string>();
        bit = 1;
        int ringBit = 0;
        void RingCell(int x, int y)
        {
            bool core = _map.TryDescribeCell(x, y, mt, self, ignore, out bool coreBlocked,
                out string occupants);
            ringCells.Add($"b{ringBit}@({x},{y})"
                + $":static={(staticBlocked & bit) != 0}"
                + $":ring={(blocked & bit) != 0}"
                + $":core={(core ? coreBlocked.ToString() : "oob")}"
                + $":chain=[{occupants}]");
            bit <<= 1;
            ringBit++;
        }
        for (int x = left; x <= right; x++) RingCell(x, top);
        for (int y = top + 1; y <= bottom; y++) RingCell(right, y);
        for (int x = right - 1; x >= left; x--) RingCell(x, bottom);
        for (int y = bottom - 1; y >= top + 1; y--) RingCell(left, y);
        {}
        // Why is no node nearer to the goal than the start? Sample the goal
        // column and report every occupancy owner, so a blockage that never
        // appears in the start ring's blocker list cannot hide.
        var owners = new List<UnitLegacy>();
        var column = new List<string>();
        for (int y = _startY; y <= _goalY; y++)
        {
            _map.DescribeCellBlockers(_goalX, y, mt, self, ignore, owners,
                out bool staticBlockedColumn);
            column.Add($"({_goalX},{y})"
                + $":static={(staticBlockedColumn ? 1 : 0)}"
                + $":units=[{string.Join(',', owners.Select(u => u.SimulationId))}]");
        }
        {}
        {}
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    bool IsNeighborPathable(int nx,int ny,int dir,int tier,uint blockMask)
    {
        if ((uint)nx >= (uint)_width || (uint)ny >= (uint)_height) return false;
        return (blockMask & TierArcMasks[tier * 8 + dir]) == 0;
    }

    static bool IsDiagonal(int dir) => dir == 0 || dir == 2 || dir == 5 || dir == 7;

    // 松弛 (对标 FUN_6f0f6cc0): 含 closestNode 维护 + 允许重开 closed
    void Relax(int nbIdx, int parentIdx, int stepCost,
        byte incomingConnectorId=0)
    {
        ref var nb = ref _nodes[nbIdx];
        int newG = _nodes[parentIdx].G + stepCost;
        if (nb.State == -1)
        {
            nb.H = Heuristic(nb.X, nb.Y, _goalX, _goalY);
            uint d2 = DistSq(nb.X, nb.Y, _goalX, _goalY);
            if (d2 < _bestDistSq) { _bestDistSq = d2; _closestNode = nbIdx; }
        }
        else
        {
            if (nb.G <= newG) { return; } // 旧路径更优
            }
        nb.Parent = parentIdx;
        nb.IncomingConnectorId=incomingConnectorId;
        nb.G = newG;
        nb.State = -2;
        PushOpen(nbIdx);
    }

    void PushOpen(int idx)
    {
        ref var n = ref _nodes[idx];
        _open.Enqueue(idx, (uint)(n.G + n.H));
    }

    // 整数分段低估启发 (对标 FUN_6f0f5030): h ≈ max*0.953 + min*0.387, admissible
    // FUN_6f111970 gives a connector destination parent.g+1, then computes
    // exactly the same goal-distance heuristic as an ordinary node.  It does
    // not pre-scan active connectors or lower h through connector chains.
    static int Heuristic(int nx,int ny,int gx,int gy)=>
        BaseHeuristic(nx,ny,gx,gy);

    static int BaseHeuristic(int nx, int ny, int gx, int gy)
    {
        int dx = Math.Abs(nx - gx) * Straight;
        int dy = Math.Abs(ny - gy) * Straight;
        int max = Math.Max(dx, dy), min = Math.Min(dx, dy);
        if ((max >> 2) < min)
        {
            int temp = (min >> 1) + min;              // 1.5 * min
            return (max >> 6) + (temp >> 2) + max + ((temp >> 7) - (max >> 4));
        }
        return max;
    }

    static uint DistSq(int ax, int ay, int bx, int by)
    {
        int dx = ax - bx, dy = ay - by;
        return (uint)(dx * dx + dy * dy);
    }

    int GetOrCreateNode(int cx, int cy)
    {
        if (cx < 0 || cx >= _width || cy < 0 || cy >= _height) return -1;
        int cell = cy * _width + cx;
        if (_nodeIndexStamp[cell] == _searchStamp) return _nodeIndex[cell];
        int idx = _nodeCount++;
        _nodeIndex[cell] = idx;
        _nodeIndexStamp[cell] = _searchStamp;
        _nodes[idx] = new PathNode { X = cx, Y = cy, State = -1,
            Parent = -1, IncomingConnectorId = 0 };
        return idx;
    }

    // 原生 goal 端整拷的判据 = trunc(末点) == trunc(原始目标) (WP11 P3)。
    bool SameGoalCell(Vec2 point) =>
        _map.CellX(point.X) == _map.CellX(_goalPoint.X)
        && _map.CellY(point.Y) == _map.CellY(_goalPoint.Y);

    // An explicitly supplied buffer belongs to the caller, never to this shared
    // search engine. Omitted buffers reuse the engine-private list, which keeps
    // repeated searches from allocating a fresh List plus array per call; the
    // returned PathResult receives its own copy so no caller can observe a later
    // search overwriting its route.
    List<Vec2> PrepareResultBuffer(List<Vec2> buffer,int capacity)
    {
        var target=buffer??ResultBuffer;
        target.Clear();
        target.EnsureCapacity(capacity);
        return target;
    }

    PathResult Reconstruct(int endIdx, bool reached, int budget, bool exhausted = false,
        bool snapToGoal = true,List<Vec2> resultBuffer = null)
    {
        List<int> pathNodes = _reconstructNodes;
        pathNodes.Clear();
        int cur = endIdx;
        int guard = 0;
        while (cur != -1 && guard++ < _nodeCount + 1)
        {
            pathNodes.Add(cur);
            cur = _nodes[cur].Parent;
        }
        pathNodes.Reverse();
        var points=PrepareResultBuffer(resultBuffer,pathNodes.Count);
        foreach(int node in pathNodes)
        {
            ref PathNode n=ref _nodes[node];
            points.Add(new Vec2(_map.WorldX(n.X),_map.WorldY(n.Y)));
        }
        // 粗搜无连接器边 (WP10 P6: 连接点是细搜专属), 故不产生 PathSpecialEdge。
        List<PathSpecialEdge> specialEdges=null;
        // 原生 FUN_6f0f4520 尾段 (WP11 P3 / B51, 0x6f0f4592..0x4617):
        // 起点端**无条件**整拷调用方原始起点; goal 端在"截断后与原始目标同格"
        // 时整拷原始目标点 (保留亚格精度)。
        // 注: 原生把 raw 起点 ×2 后写入, 是因为原生路点用"半格"为单位
        // (WP12 P2); 本作请求点与路点同用世界单位, 故 1:1 不需要该系数。
        if (points.Count > 0) points[0] = _startPoint;
        if (points.Count > 0 && reached && snapToGoal
            && SameGoalCell(points[^1]))
            points[^1] = _goalPoint;
        // Callers that supplied their own buffer own it; the request-private buffer
        // belongs to this search object and is only handed out with a fresh copy.
        return new PathResult(resultBuffer != null ? points : new List<Vec2>(points),
            reached, _iter, exhausted,specialEdges);
    }
}
