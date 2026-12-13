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
    internal NativeFineSlotCursor? _requestFineSlots;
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

    private int FineBranch() => PathCursorBranchSystem.FineBranch(this);
    private int CoarseBranch() => PathCursorBranchSystem.CoarseBranch(this);

    public bool TestRunFineSearch() => PathCursorBranchSystem.TestRunFineSearch(this);

    public int Ladder() => PathCursorBranchSystem.Ladder(this);

    public void Reset() => PathCursorBranchSystem.Reset(this);

    internal bool RunFineSearch(WorldPt origin, WorldPt goal, bool allowConnectors = true) =>
        PathCursorFineSearchSystem.RunFineSearch(this, origin, goal, allowConnectors);

    internal void SyncNativeFineCursor() => PathCursorFineSearchSystem.SyncNativeFineCursor(this);
    internal void InstallRequestFineSlots(IReadOnlyList<WorldPt> slots) =>
        PathCursorFineSearchSystem.InstallRequestFineSlots(this, slots);

    internal bool ConnectorEnabled(byte id)
        => FineEngine != null && id < FineEngine.Connections.Count
            && (FineEngine.Connections[id].flag & 1) != 0;

    internal bool TryConnectorLanding(WorldPt landing)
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
    internal bool RunCoarseSearch() => PathCursorCoarseSearchSystem.RunCoarseSearch(this);

    private bool SearchThrottleTryStart(ref long stamp, uint interval) =>
        PathCursorCoarseSearchSystem.SearchThrottleTryStart(this, ref stamp, interval);

    // 扁平消费层仅供不挂生产记录链的组件夹具；生产链使用上方原生槽游标。
    internal int _fineIndex;
    public int FineDebugIndex => _fineIndex;               // 诊断：消费游标位置
    public void ClearFineBuffer()
    {
        FineWaypoints.Clear();
        FineCount = 0; FineSlotCount = 0; FineSlotCursor = -1;
        _fineIndex = 0;
        _requestFineSlots = null;
        StepValid = false;
    }
    internal bool ConsumeFine() => PathCursorFineSearchSystem.ConsumeFine(this);


    // 朝航点的下一格（主轴优先；同行/列 = 直进）。速度/角度由 ConsumeMember 对 CurrentTarget 取，
    // settle 单步否决查的就是本格邻域。
    private static WorldPt StepCellToward(WorldPt pos, WorldPt wp)
    {
        float dx = wp.X - pos.X, dy = wp.Y - pos.Y;
        return MathF.Abs(dx) >= MathF.Abs(dy)
            ? new WorldPt(pos.X + MathF.Sign(dx), pos.Y)
            : new WorldPt(pos.X, pos.Y + MathF.Sign(dy));
    }
    internal WorldPt FineTarget() =>
        FineWaypoints.Count > 0 && _fineIndex < FineWaypoints.Count
            ? FineWaypoints[_fineIndex]
            : CoarseWaypoints.Length > 0 ? CoarseWaypoints[0] : default;
    // 1125b0→114340：从当前粗槽前一项开始，测试再前一项的走廊；
    // 首个不可通的候选使游标停在它后一项，全部可通则归零。
    internal void RelocateNearWaypoint()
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
    internal bool ExecuteCoarseStep()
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
    internal void ClearRoute()
    {
        CoarseWaypoints = Array.Empty<WorldPt>();
        CoarseCursor = -1;
        Status &= ~NativeConstants.CurBit20Closed; // 114e90@114eb0
    }

    internal static float DistanceSq(WorldPt a, WorldPt b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }
    internal static bool Near(WorldPt a, WorldPt b)
        => DistanceSq(a, b) <= NativeConstants.NearThresholdSq;
}
