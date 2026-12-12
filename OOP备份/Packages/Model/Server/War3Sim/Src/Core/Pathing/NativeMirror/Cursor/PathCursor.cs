using System;
using System.Linq;
namespace ET.StandalonePathing.Cursor;

using Core;
using Search;
using System.Collections.Generic;

// 游标 FSM —— FA-D4~D7（this = CLrPath 实例）
// 返回码：0=走了/继续 1=等待活着 2=等待 3=阶梯步进成功 4=阶梯排空（终态）

[EnableClass]
public sealed class PathCursor
{
    public WorldPt[] CoarseWaypoints = Array.Empty<WorldPt>();
    public int CoarseCapacity;
    public WorldPt SharedTarget;
    public WorldPt? RefreshComparePoint;
    public WorldPt RequestTargetMirror;
    public int FineSlotCount;
    public int CoarseCursor;
    public int FineSlotCursor = -1;
    public int FineCount;                                       // 独立消费层剩余槽数（兼容现有行为模型）
    public long RefreshStampA, RefreshStampB;
    public uint Status;
    public uint QueryMask9C = 0x0F000001u;
    public int WaitCounter;
    public int LadderDepth;
    public CellRecordTable.Record Record;

    public WorldPt AdaptiveTarget;
    public List<WorldPt> FineWaypoints = new();
    private NativeFineSlotCursor? _requestFineSlots;
    public WorldPt PublishedFineTarget => _requestFineSlots?.SelectMoveTarget(
        RefreshComparePoint ?? SharedTarget, 1f) ?? (RefreshComparePoint ?? SharedTarget);
    public WorldPt StepTarget;                                   // 本拍步进格端点（门查=速度方向，吸附步进对位）
    public bool StepValid;
    // 112230's in/out waypoint is separate from the active fine-slot target.
    // 1123b0 retains 114430's output on wait/blocker returns, but restores
    // the caller's original operand before entering 1139e0.
    public WorldPt? DispatchWaypoint;
    public float ArrivalRadius;
    public float SizeDim;
    public WorldPt UnitPos;                                      // 消费方注入
    public Execution.RlAgent? LocalAgent;                        // 112890→114ab0 当前代理
    public NativeRng? Rng;                                       // 115120 长档使用共享世界 RNG
    public CellRecordTable.Record? SelfPresenceA0;
    public Execution.PyramidCellRecordSource? LocalRecords;      // 0f5230 基础格链源
    public Execution.PathingSingleton? LocalScan;                // 单次邻域桶与尺寸档
    public Execution.MotionHost? Host;                           // 位置真值端点（步进/贴合写回）
    private WorldPt? _dispatchPosition;
    public WorldPt PosNow => _dispatchPosition ?? (Host != null ? new WorldPt(Host.PosX, Host.PosY) : UnitPos);
    public WorldPt CurrentTarget => _requestFineSlots != null
        ? _requestFineSlots.SelectMoveTarget(RefreshComparePoint ?? SharedTarget, 1f)
        : FineWaypoints.Count > 0 && _fineIndex < FineWaypoints.Count
            ? FineWaypoints[_fineIndex] : SharedTarget;
    public SearchEngine FineEngine;                              // 细搜引擎
    public Placement.PlacementQuery ArcQuery;                    // 脚印占位查询上下文（FA-D5/112890）
    public int ArcClass;                                         // 尺寸档
    public long Tick;

    public int Dispatch()
    {
        StepValid = false;
        DispatchWaypoint = null;
        if ((Status & NativeConstants.CurBit20Closed) != 0) return 0x100000;
        if (WaitCounter != 0) { WaitCounter--; return 1; }
        if (Record != null && Record.Stamp38 == -1) Record = null;
        int r = FineBranch();
        if (r == 0) r = CoarseBranch();
        return r;
    }

    // 116ee0 -> 11c320 -> 112230 passes the predicted point, before
    // 11c570 settles the host. Search and frontier must use that same point.
    public int Dispatch(WorldPt predictedPosition)
    {
        var previous = _dispatchPosition;
        _dispatchPosition = predictedPosition;
        try { return Dispatch(); }
        finally { _dispatchPosition = previous; }
    }

    public void ReleaseSearchQuota()
    {
        Status &= ~NativeConstants.CurBit25Coarse;
    }

    // 115200 releases the OLD queue/bucket before changing its selector.
    public void SetObjectAnchor(bool present)
    {
        if (((Status & NativeConstants.CurBit26) != 0) == present) return;
        ReleaseSearchQuota();
        Status = present ? Status | NativeConstants.CurBit26 : Status & ~NativeConstants.CurBit26;
    }

    private int FineBranch()
    {
            if (!FinePending)
            {
                if ((Status & NativeConstants.CurBit21Fine) == 0)
                {
                    FineWaypoints = new List<WorldPt> { AdaptiveTarget };
                    FineCount = 2; _fineIndex = 0;
                    FineSlotCount = 1; FineSlotCursor = 0;
                    InstallRequestFineSlots(new List<WorldPt> { AdaptiveTarget });
                    return 0; // 随后的 112660 见 cursor=0，直接走粗分支
                }
            bool ok = FineEngine != null && RunFineSearch(PosNow, AdaptiveTarget);
            if (!ok)
            {
                return 2;
            }
            // 1122b0@112364..11236c：新结果安装后先 112460(allowConnector=0)，
            // 再由 112660 判断当前活动槽是否贴近。
            _requestFineSlots?.Consume(false, 1f, _ => false, _ => false, out _);
            SyncNativeFineCursor();
        }
        return StepOnce();
    }

    private int StepOnce()
    {
        if (LocalRecords != null && _requestFineSlots != null)
        {
            int result = _requestFineSlots.Step(PosNow, false, 1f, ConnectorEnabled,
                TryConnectorLanding, ref WaitCounter, ref CoarseCursor);
            SyncNativeFineCursor();
            return result;
        }
        if (FinePending)
        {
            var pos = PosNow;
            var wp = FineTarget();
            // 112660: threshold² < d² 时直接返回 0；贴近活动槽才推进。
            if (!Near(pos, wp)) return 0;
            if (!ConsumeFine())
            {
                WaitCounter = Math.Max(WaitCounter, NativeConstants.BackoffTicks);
                return 2;
            }
            CoarseCursor = -1;
            return 1;
        }
        return 0;
    }

    private int CoarseBranch()
    {
        if (!FetchCoarse()) return 2;
        DispatchWaypoint = CoarseWaypoints[CoarseCursor];
        int r = NearReset();
        if (r == 2) return 2;
        if (r == 0)
        {
            // 1137c0 -> 1125b0 can advance and overwrite the same operand.
            DispatchWaypoint = CoarseWaypoints[CoarseCursor];
            if (ExecuteCoarseStep())
            {
                // 114430 已发射当前粗槽；消费层须朝该槽授速。
                StepTarget = CoarseWaypoints[CoarseCursor];
                StepValid = true;
                return 0;
            }
            // 1123b0@11240e..112439：收集非空后验证阻挡身份；无有效身份且
            // 等待计数为零时，进入 1139e0 阶梯，而不是无条件返 1。
            if (LocalRecords != null)
            {
                if (LocalAgent?.Blocker != null || WaitCounter > 0) return 1;
                DispatchWaypoint = null;
                return Ladder();
            }
            return 1;
        }
        DispatchWaypoint = null;
        return Ladder();
    }

    private bool FetchCoarse()
    {
        if (CoarseCursor < 0 || CoarseCapacity <= CoarseCursor) return RunCoarseSearch();
        return CoarseCursor < CoarseWaypoints.Length;
    }

    private int NearReset()
    {
        var wp = CoarseWaypoints[CoarseCursor];
        // 1137c0: COMISS threshold², distance²; JAE only on ordered ≤.
        // 1137c0 compares mover/base coordinates; only 1122b0 converts
        // positions to the half-resolution fine domain before 112660.
        if (!(DistanceSq(PosNow, wp) * CoarseCellsPerWorldUnit * CoarseCellsPerWorldUnit
            <= NativeConstants.NearThresholdSq))
        {
            Reset();
            return 0;
        }
        if (CoarseCursor != 0) { Reset(); RelocateNearWaypoint(); return 0; }
        if (LocalRecords != null && _requestFineSlots != null && _requestFineSlots.Cursor != 0)
        {
            bool ok = _requestFineSlots.Consume(true, 1f, ConnectorEnabled, TryConnectorLanding, out _);
            SyncNativeFineCursor();
            if (!ok && WaitCounter < NativeConstants.BackoffTicks) WaitCounter = NativeConstants.BackoffTicks;
            CoarseCursor = -1;
            return 2;
        }
        if (FineSlotCursor > 0 && FinePending)
        {
            bool ok = ConsumeFine();
            if (!ok && WaitCounter < NativeConstants.BackoffTicks) WaitCounter = NativeConstants.BackoffTicks;
            CoarseCursor = -1;
            return 2;
        }
        return 4;
    }

    public bool TestRunFineSearch()
    {
        return RunFineSearch(PosNow, AdaptiveTarget);
    }

    public int Ladder()
    {
        if (StepProbe()) return 3;
        if (LadderDepth == 0) RearmLadder();
        if (LadderDepth == 1)
        {
            return 4;
        }
        ClearRoute();
        LadderDepth--;
        return 1;
    }

    public void Reset()
    {
        Status &= ~NativeConstants.CurBit20Closed;
        LadderDepth = 0;
        WaitCounter = 0;
    }

    private void RearmLadder()
    {
        // 115120 receives base-cell coordinates. Native Rig uses two base
        // cells per simulated world unit; legacy component rigs use one.
        float dx = (PosNow.X - AdaptiveTarget.X) * CoarseCellsPerWorldUnit;
        float dy = (PosNow.Y - AdaptiveTarget.Y) * CoarseCellsPerWorldUnit;
        float distanceSq = dx * dx + dy * dy;
        bool shortTier = !(distanceSq > NativeConstants.LadderNearSq);
        LadderDepth = shortTier ? 2 : 7 + (Rng?.Next(2) ?? (int)(Tick % 2));
    }

    private bool StepProbe()
    {
        if (LocalRecords == null || LocalScan == null) return false;
        return Execution.PresenceRingProbe.Contains(LocalRecords.Value.Pyramid,
            new WorldPt(PosNow.X * CoarseCellsPerWorldUnit,
                PosNow.Y * CoarseCellsPerWorldUnit).FloorCell(), Record, LocalScan.SizeClass);
    }

    private bool RunFineSearch(WorldPt origin, WorldPt goal, bool allowConnectors = true)
    {
        if (FineEngine == null) return false;
        if (!SearchThrottleTryStart(ref RefreshStampB, NativeConstants.SearchIntervalFine)) return false;
        // 1133ad: a coarse search leaves bit25 set until 114f50 releases its
        // queue membership; only then does the fine branch select its bucket.
        if ((Status & NativeConstants.CurBit25Coarse) != 0)
            ReleaseSearchQuota();
        int bucket = SelectStatBucket();
        FineEngine?.Pyramid?.BakePendingFlush();      // 6f113380 Begin 前 6f109ab0 增量重烘对位
        // The original clears both entity AABBs after admission, then rebakes
        // them after search, slot installation, and quota accounting.
        UpdateFineRecordRectangles(clear: true);
        try
        {
            FineEngine.ConnGateD8 = allowConnectors ? 1 : 0;
            bool ok = RunFineSearchBody(origin, goal);
            Status = FineEngine.ReconstructedConnectorCount != 0
                ? Status | NativeConstants.CurBit24HasConnectors
                : Status & ~NativeConstants.CurBit24HasConnectors;
            return ok;
        }
        finally { UpdateFineRecordRectangles(clear: false); }
    }

    private void UpdateFineRecordRectangles(bool clear)
    {
        var pyramid = FineEngine?.Pyramid;
        if (pyramid == null) return;
        if (SelfPresenceA0 != null)
            pyramid.UpdateWorldRectangle(SelfPresenceA0.Bounds1c, clear);
        if (Record != null)
            pyramid.UpdateWorldRectangle(Record.Bounds1c, clear);
    }

    private bool RunFineSearchBody(WorldPt origin, WorldPt goal)
    {
        FineEngine.Scale90 = DiagnosticFineScale90Override
            ?? (1 << (Execution.PathingSingleton.ClassifySize(SizeB4) >> 1));
        FineEngine.ChannelShift = (int)((Status >> 30) * 2);
        FineEngine.ExpandBudget = Budget86;
        var from = origin.FloorCell();
        var to = goal.FloorCell();
        int r = FineEngine.Begin(from, to, 1 << 0, (int)Tick);
        if (r == 0)
        {
            AccountFineSearch(); // 1134cb→1134fd：10f400 返回后不按结果跳过归账
            return false;
        }
        if (r == 1)
        {
            // 6f10f400 平凡返回后，6f113380 仍按本次 0 次消耗归账。
            AccountFineSearch();
            FineWaypoints = new List<WorldPt> { goal }; _fineIndex = 0; FineCount = 2;
            FineSlotCount = 1; FineSlotCursor = 0; // 10f160 只追加 1 个 Vec2 槽
            InstallRequestFineSlots(new List<WorldPt> { goal });
            Status &= ~NativeConstants.CurBit29FineOff;
            return true;
        }
        int done;
        while ((done = FineEngine.Pump()) == -1)
        {
            if (FineEngine._open.Count == 0 && FineEngine.Expanded > 0) break;   // 堆空（churn 尽）
            if (FineEngine.Expanded > FineEngine.ExpandBudget) break;
        }
        AccountFineSearch();
        if (done != -1 && done == FineEngine.CellGoal)
        {
            FineWaypoints = FineEngine.BuildPath(done).ConvertAll(p => new WorldPt(p.X, p.Y));
            _fineIndex = 0;                               // 新搜索：消费游标复位
            FineCount = 2 * FineWaypoints.Count;
            FineSlotCount = FineCount; FineSlotCursor = 0;
            InstallRequestFineSlots(FineEngine.BuildNativeFineSlots(done, origin, goal));
            Status &= ~NativeConstants.CurBit29FineOff;
            if (FineWaypoints.Count > 0)
            {
                var fw = FineWaypoints[0];
            }
            return true;
        }
        // 未达目标：adaptive 写回 + 最近节点回退（行为级：朝最近可达点走 = 贴近被挡目标）
        AdaptiveTarget = origin;
        if (FineEngine.BestCell >= 0)
        {
            var br = FineEngine.Records[FineEngine.BestCell];
            if (FineEngine.BestCell != FineEngine.CellStart)
            {
                AdaptiveTarget = new WorldPt(br.X + 0.5f, br.Y + 0.5f);
                FineWaypoints = FineEngine.BuildPath(FineEngine.BestCell).ConvertAll(p => new WorldPt(p.X, p.Y));
                _fineIndex = 0;
                FineCount = 2 * FineWaypoints.Count;
                FineSlotCount = FineCount; FineSlotCursor = 0;
                InstallRequestFineSlots(FineEngine.BuildNativeFineSlots(FineEngine.BestCell, origin, AdaptiveTarget));
                Status |= NativeConstants.CurBit29FineOff;
                if (FineWaypoints.Count > 0)
                {
                    var fw = FineWaypoints[0];
                }
                return true;
            }
            // 10f400 path C appends the exact origin when best == start.
            // 113380 still returns 1 and marks +24 as a partial endpoint.
            FineWaypoints = new List<WorldPt> { origin };
            _fineIndex = 0; FineCount = 2;
            FineSlotCount = 1; FineSlotCursor = 0;
            InstallRequestFineSlots(new List<WorldPt> { origin });
            if (origin.X != goal.X || origin.Y != goal.Y)
                Status |= NativeConstants.CurBit29FineOff;
            else
                Status &= ~NativeConstants.CurBit29FineOff;
            return true;
        }
        return false;
    }

    private void AccountFineSearch()
    {
        StatBuckets[SelectStatBucket()] += FineEngine.Expanded;
        if (FineEngine.Expanded < 0x20) RefreshStampB = 0;
    }
    private void InstallRequestFineSlots(IReadOnlyList<WorldPt> slots)
    {
        _requestFineSlots = new NativeFineSlotCursor(slots, -1);
        _requestFineSlots.InstallSearchResult();
        SyncNativeFineCursor();
    }
    private void SyncNativeFineCursor()
    {
        if (_requestFineSlots == null) return;
        FineSlotCount = _requestFineSlots.Slots.Count;
        FineSlotCursor = _requestFineSlots.Cursor;
    }
    private bool ConnectorEnabled(byte id)
        => FineEngine != null && id < FineEngine.Connections.Count
            && (FineEngine.Connections[id].flag & 1) != 0;

    private bool TryConnectorLanding(WorldPt landing)
    {
        if (Host == null) return false;
        Host.PosX = landing.X;
        Host.PosY = landing.Y;
        return true;
    }
    public SearchEngine CoarseEngine;
    public int CoarseCellsPerWorldUnit = 1;
    public float SizeB4;

    public readonly int[] StatBuckets = new int[4];
    public int StatThresholdU16 = 400;
    public int Budget86 = 400;
    public int? DiagnosticFineScale90Override;         // Isolated probe only; null preserves native sizing.
    public Execution.PathingSingleton Sys;             // 6f113870 入口更新 DAT_6fbc5fe8

    public bool NeedsTargetRefresh(WorldPt target, long now, out bool refreshSignal)
    {
        // 独立构造的游标首次请求前以入世点初始化；后续只由 1152d0 模型更新。
        if (RefreshComparePoint == null) RefreshComparePoint = PosNow;
        var pos = RefreshComparePoint.Value;
        // 114590 floors base-cell coordinates before shifting by one.
        // Native Rig stores points in half-resolution fine coordinates.
        int Quantize(float value) => (int)MathF.Floor(value * CoarseCellsPerWorldUnit) >> 1;
        bool sameCell = Quantize(pos.X) == Quantize(target.X)
                     && Quantize(pos.Y) == Quantize(target.Y);
        if (sameCell) { refreshSignal = true; return false; }
        refreshSignal = unchecked((uint)(now - RefreshStampA)) >= 10u
                     && unchecked((uint)(now - RefreshStampB)) >= 10u;
        return true;
    }

    // 行为级强制重搜桩；无目标参数的调用只重置节流戳。
    public void RequestReSearch() { RefreshStampA = 0; RefreshStampB = 0; }
    public void RequestReSearch(WorldPt target)
    {
        CoarseWaypoints = Array.Empty<WorldPt>(); CoarseCapacity = 0; CoarseCursor = -1;
        ClearFineBuffer();
        Status &= ~(NativeConstants.CurBit20Closed | NativeConstants.CurBit28CoarseOff
                  | NativeConstants.CurBit29FineOff);
        WaitCounter = 0; LadderDepth = 0;
        AdaptiveTarget = target;
        RefreshComparePoint = target;     // 6f1152d0@6f1152f5..6f1152fd
        RequestTargetMirror = target;     // 6f1152d0@6f115302..6f11530a
    }

    // 119df0 calls 114e90(-1,1,0,1) for each member: discard both route
    // buffers, clear the wait state and bit28/29, but keep bit30/31 and target fields
    // and the quota node (arg10=0, so 114f50 is not called).
    public void ResetForClusterRearm()
    {
        CoarseWaypoints = Array.Empty<WorldPt>(); CoarseCapacity = 0; CoarseCursor = -1;
        ClearFineBuffer();
        Status &= ~(NativeConstants.CurBit20Closed | NativeConstants.CurBit28CoarseOff
                  | NativeConstants.CurBit29FineOff);
        WaitCounter = 0; LadderDepth = 0;
    }

    public int SelectStatBucket()
    {
        if ((Status & NativeConstants.CurBit25Coarse) != 0) return 3;
        if (Budget86 <= StatThresholdU16) return 2;
        if ((Status & NativeConstants.CurBit26) != 0) return 1;
        return 0;
    }

    public bool FinePending => _requestFineSlots != null
        ? (uint)_requestFineSlots.Cursor < (uint)_requestFineSlots.Slots.Count
        : (uint)FineSlotCursor < (uint)FineSlotCount; // 6f1195ab..b1

    public bool RunRequestSearch(WorldPt selectedMemberPosition, bool allowConnectors = true)
    {
        Sys?.UpdateSizeClass(SizeB4);
        var goal = AdaptiveTarget;
        bool ok;
        if ((Status & NativeConstants.CurBit21Fine) == 0)
        {
            // 113870@113969..113970 将变换后的 float 点对直接追加；不做 CellPos 截断。
            FineWaypoints = new List<WorldPt> { goal };
            _fineIndex = 0; FineCount = 2; FineSlotCount = 1; FineSlotCursor = 0;
            InstallRequestFineSlots(new List<WorldPt> { goal });
            ok = true;
        }
        else ok = RunFineSearch(selectedMemberPosition, goal, allowConnectors);
        if (ok) ResetRequestFrontier(); // 115ef0→112580
        return ok;
    }
    public void ResetRequestFrontier()
    {
        _requestFineSlots?.ResetFrontier();
        SyncNativeFineCursor();
    }
    private bool RunCoarseSearch()
    {
        return RunCoarseSearchBody();
    }

    private bool CoarseThrottleTryStart()
        => SearchThrottleTryStart(ref RefreshStampA, NativeConstants.SearchIntervalCoarse);

    private bool SearchThrottleTryStart(ref long stamp, uint interval)
    {
        uint now = unchecked((uint)Tick);
        uint last = unchecked((uint)stamp);
        if (last > now)
        {
            last = unchecked(now - interval); // 115060@115074 回绕 refill
            stamp = last;
        }
        if (unchecked(now - last) < interval) return false;
        stamp = now;
        return true;
    }

    private bool RunCoarseSearchBody()
    {
        if (CoarseEngine == null) return false;
        if (!CoarseThrottleTryStart()) return false;   // 6f115060 mode 0
        Status |= NativeConstants.CurBit25Coarse;
        var selfPresence = SelfPresenceA0;
        var targetPresence = Record;
        if (selfPresence != null) selfPresence.State40 = unchecked(selfPresence.State40 + 1);
        if (targetPresence != null) targetPresence.State40 = unchecked(targetPresence.State40 + 1);
        try
        {
        bool ok = false;
        var coarseTarget = LocalRecords != null ? CurrentTarget : SharedTarget;
        int gridScale = CoarseCellsPerWorldUnit;
        if (gridScale != 1 && gridScale != 2) throw new InvalidOperationException("Unsupported coarse grid scale");
        var from = new WorldPt(PosNow.X * gridScale, PosNow.Y * gridScale).FloorCell();
        var to = new WorldPt(coarseTarget.X * gridScale, coarseTarget.Y * gridScale).FloorCell();
        if (CoarseEngine.ArcQuery != null)
        {
            CoarseEngine.ArcQuery.SelfRecord = Record;
            CoarseEngine.ArcQuery.NativeCoarseQuery = true;
        }
        int r = CoarseEngine.Begin(from, to, 1 << 0, (int)Tick);
        if (r == 1)
        {
            // 0f4860@0f48a0→0f4500：平凡同格仍把精确目标追加成 1 个粗航点。
            CoarseWaypoints = new[] { coarseTarget };
            CoarseCapacity = 1; CoarseCursor = 0;
            ok = true;
        }
        if (r == 2)
        {
            CoarseEngine.ArcClass = Execution.PathingSingleton.ClassifySize(SizeB4);
            CoarseEngine.ExpandBudget = 700;
            int done = -1;
            for (int i = 0; i < 100000; i++)
            {
                done = CoarseEngine.Pump();
                if (done >= 0) { ok = true; break; }
                if (done == -1 && (CoarseEngine._open.Count == 0
                    || CoarseEngine.Expanded > CoarseEngine.ExpandBudget)) break;
            }
            int cell = done >= 0 ? done : CoarseEngine.BestCell;
            if (cell >= 0)
            {
                // 0f4860：无进展仅追加精确起点；partial 将 best 格心作假目标，
                // 其余沿 0f4520 父链重建，并由末端量化判决定首槽是否吸附。
                WorldPt[] wps;
                if (done < 0 && cell == CoarseEngine.CellStart)
                    wps = new[] { PosNow };
                else
                {
                    var rec = CoarseEngine.Records[cell];
                    var nativeTarget = done >= 0
                        ? new WorldPt(coarseTarget.X * gridScale, coarseTarget.Y * gridScale)
                        : new WorldPt(rec.X + 0.5f, rec.Y + 0.5f);
                    var nativeSlots = CoarseEngine.BuildNativeCoarseSlots(cell,
                        new WorldPt(PosNow.X * gridScale, PosNow.Y * gridScale), nativeTarget);
                    wps = nativeSlots.ConvertAll(p => new WorldPt(p.X / gridScale, p.Y / gridScale)).ToArray();
                }
                CoarseWaypoints = wps;
                CoarseCapacity = wps.Length;
                // 1135e0@113735 → 114fc0(level=0): count-1，非零再减一。
                // 0f4520 的槽 0 在终点侧，末槽是精确起点；从倒数第二槽走向终点。
                CoarseCursor = wps.Length > 1 ? wps.Length - 2 : 0;
                ok = wps.Length > 0;
            }
        }
        StatBuckets[3] += CoarseEngine.Expanded;
        if (StatBuckets[3] < 0x40) RefreshStampA = 0;
        bool endAtTarget = CoarseWaypoints.Length > 0
            && CoarseWaypoints[0].X == coarseTarget.X && CoarseWaypoints[0].Y == coarseTarget.Y;
        if (endAtTarget) Status &= ~NativeConstants.CurBit28CoarseOff;
        else Status |= NativeConstants.CurBit28CoarseOff;
        return ok;
        }
        finally
        {
            if (targetPresence != null) targetPresence.State40 = unchecked(targetPresence.State40 - 1);
            if (selfPresence != null) selfPresence.State40 = unchecked(selfPresence.State40 - 1);
        }
    }
    // 扁平消费层仅供不挂生产记录链的组件夹具；生产链使用上方原生槽游标。
    private int _fineIndex;
    public int FineDebugIndex => _fineIndex;               // 诊断：消费游标位置
    public void ClearFineBuffer()
    {
        FineWaypoints.Clear();
        FineCount = 0; FineSlotCount = 0; FineSlotCursor = -1;
        _fineIndex = 0;
        _requestFineSlots = null;
        StepValid = false;
    }
    private bool ConsumeFine()
    {
        if (FineWaypoints.Count == 0) { ClearFineBuffer(); return false; }
        if (_fineIndex < FineWaypoints.Count - 1) _fineIndex++;
        FineCount = Math.Max(0, FineCount - 2);
        FineSlotCursor = Math.Min(FineSlotCount, FineSlotCursor + 2);
        return FineCount >= 0;
    }

    // 朝航点的下一格（主轴优先；同行/列 = 直进）。速度/角度由 ConsumeMember 对 CurrentTarget 取，
    // settle 单步否决查的就是本格邻域。
    private static WorldPt StepCellToward(WorldPt pos, WorldPt wp)
    {
        float dx = wp.X - pos.X, dy = wp.Y - pos.Y;
        return MathF.Abs(dx) >= MathF.Abs(dy)
            ? new WorldPt(pos.X + MathF.Sign(dx), pos.Y)
            : new WorldPt(pos.X, pos.Y + MathF.Sign(dy));
    }
    private WorldPt FineTarget() =>
        FineWaypoints.Count > 0 && _fineIndex < FineWaypoints.Count
            ? FineWaypoints[_fineIndex]
            : CoarseWaypoints.Length > 0 ? CoarseWaypoints[0] : default;
    // 1125b0→114340：从当前粗槽前一项开始，测试再前一项的走廊；
    // 首个不可通的候选使游标停在它后一项，全部可通则归零。
    private void RelocateNearWaypoint()
    {
        int next = CoarseCursor - 1;
        var pos = PosNow;
        while (next > 0)
        {
            var candidate = CoarseWaypoints[next - 1];
            if (!CorridorClear(pos, candidate)) break;
            next--;
        }
        CoarseCursor = next;
    }

    public bool CorridorClear(WorldPt from, WorldPt to)
    {
        float dx = to.X - from.X, dy = to.Y - from.Y;
        float length = MathF.Sqrt(dx * dx + dy * dy);
        return length <= 0f || CorridorScan(from, dx / length, dy / length, length);
    }

    private bool CorridorScan(WorldPt exit, float ux, float uy, float len)
    {
        return true;
    }
    private bool ExecuteCoarseStep()
    {
        var wp = CoarseWaypoints[CoarseCursor];
        // 115480 scans complete corridors only during 114340 coarse-slot
        // relocation. 112890 itself probes the immediate forward frontier.
        if (LocalAgent != null && LocalRecords != null && LocalScan != null)
        {
            bool pass = Execution.FootprintExecution.ExecuteCoarseStep(LocalAgent, SelfPresenceA0,
                PosNow, wp, QueryMask9C, LocalRecords.Value, LocalScan, CoarseCellsPerWorldUnit);
            return pass;
        }
        if (ArcQuery == null) return true;
        float dx = wp.X - PosNow.X, dy = wp.Y - PosNow.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        float stepWorld = 1f / CoarseCellsPerWorldUnit;
        if (len > stepWorld) { dx *= stepWorld / len; dy *= stepWorld / len; }
        var target = new WorldPt((PosNow.X + dx) * CoarseCellsPerWorldUnit,
            (PosNow.Y + dy) * CoarseCellsPerWorldUnit).FloorCell();
        return Placement.Footprint.ProbeClass(ArcQuery, target, 0);
    }
    private void ClearRoute()
    {
        CoarseWaypoints = Array.Empty<WorldPt>();
        CoarseCursor = -1;
        Status &= ~NativeConstants.CurBit20Closed; // 114e90@114eb0
    }

    private static float DistanceSq(WorldPt a, WorldPt b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }
    private static bool Near(WorldPt a, WorldPt b)
        => DistanceSq(a, b) <= NativeConstants.NearThresholdSq;
}
