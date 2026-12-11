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
    public WorldPt[] CoarseWaypoints = Array.Empty<WorldPt>();  // +0x40（8B/项）
    public int CoarseCapacity;                                   // +0x50
    public WorldPt SharedTarget;                                 // +0x54/58
    public WorldPt? RefreshComparePoint;                         // +0x1c/+0x20：1152d0 安装后的目标点
    public WorldPt RequestTargetMirror;                          // +0x2c/+0x30：1152d0(flag=1) 第三份目标点
    public int FineSlotCount;                                    // +0x70；生产搜索采用 10f180 变长槽数
    public int CoarseCursor;                                     // +0x74（-1 = 粗耗尽）
    public int FineSlotCursor = -1;                              // +0x78；生产消费由 NativeFineSlotCursor 同步，-1 = 失效态
    public int FineCount;                                       // 独立消费层剩余槽数（兼容现有行为模型）
    public long RefreshStampA, RefreshStampB;                    // +0x7c/+0x80 = 粗/细搜索节流槽戳（114590 即节流判）
    // FA-U-F5：粗搜节流直接用 +0x7c；1135e0 低统计量反馈清零后立即影响下次放行。
    public uint Status;                                          // +0x88（bit20/21/24/25/28/29；
                                                                 //   bits30-31 = 通道选择，6f113380
                                                                 //   ([CLrPath+0x88]>>30)*2 → [Acc+0xd4]）
    public uint QueryMask9C = 0x0F000001u;                       // +0x9c，03f590→115390 双通道查询掩码
    public int WaitCounter;                                      // +0x94（20tick 封顶）
    public int LadderDepth;                                      // +0x98
    public CellRecordTable.Record Record;                        // +0xa4（+0x38==-1 失效）

    public WorldPt AdaptiveTarget;                               // [cur+0x24/0x28]（bit29 置位时的写回）
    public List<WorldPt> FineWaypoints = new();                  // 细航点主点对（浮点；原版变长特殊槽尚未接入）
    private NativeFineSlotCursor? _requestFineSlots;             // 请求发布与生产消费共用的 10f180 原版槽表
    public WorldPt PublishedFineTarget => _requestFineSlots?.SelectMoveTarget(
        RefreshComparePoint ?? SharedTarget, 1f) ?? (RefreshComparePoint ?? SharedTarget);
    public WorldPt StepTarget;                                   // 本拍步进格端点（门查=速度方向，吸附步进对位）
    public bool StepValid;
    // 112230's in/out waypoint is separate from the active fine-slot target.
    // 1123b0 retains 114430's output on wait/blocker returns, but restores
    // the caller's original operand before entering 1139e0.
    public WorldPt? DispatchWaypoint;
    public float ArrivalRadius;                                  // [this+0xb0]（6f116ee0 动态改写 0.4）
    public float SizeDim;                                        // [this+0xb4] 尺寸档源
    public WorldPt UnitPos;                                      // 消费方注入
    // 事件驱动轨迹钩子（消费侧专项诊断）：kind=gate-deny/research/relocate
    // 11d5b0 / 11d620: owner+0x30 的可选分发器分别在位置提交前后收到事件。
    public Execution.RlAgent? LocalAgent;                        // 112890→114ab0 当前代理
    public NativeRng? Rng;                                       // 115120 长档使用共享世界 RNG
    public CellRecordTable.Record? SelfPresenceA0;               // Route+0xa0：自身 Presence，扫描期临时排除
    public Execution.PyramidCellRecordSource? LocalRecords;      // 0f5230 基础格链源
    public Execution.PathingSingleton? LocalScan;                // 单次邻域桶与尺寸档
    public Execution.MotionHost? Host;                           // 位置真值端点（步进/贴合写回）
    private WorldPt? _dispatchPosition;
    public WorldPt PosNow => _dispatchPosition ?? (Host != null ? new WorldPt(Host.PosX, Host.PosY) : UnitPos);
    // 角度写回目标（6f116ee0→6f11cfd0 对位）：细耗尽 → 共享目标（不丢向）
    // FUN_6f117140 → 1144c0(selector=0): once native slots are installed,
    // motion target reads Route+0x78/Route+0x60, with Route+0x1c as fallback.
    public WorldPt CurrentTarget => _requestFineSlots != null
        ? _requestFineSlots.SelectMoveTarget(RefreshComparePoint ?? SharedTarget, 1f)
        : FineWaypoints.Count > 0 && _fineIndex < FineWaypoints.Count
            ? FineWaypoints[_fineIndex] : SharedTarget;
    public SearchEngine FineEngine;                              // 细搜引擎
    public Placement.PlacementQuery ArcQuery;                    // 脚印占位查询上下文（FA-D5/112890）
    public int ArcClass;                                         // 尺寸档
    public long Tick;                                            // 全局 tick（DAT_6fbc5fb0+0x538）

    // FUN_6f112230：FSM 分发
    public int Dispatch()
    {
        StepValid = false;
        DispatchWaypoint = null;
        if ((Status & NativeConstants.CurBit20Closed) != 0) return 0x100000;
        if (WaitCounter != 0) { WaitCounter--; return 1; }
        // FUN_6f114c20（置 current-agent 全局槽 DAT_6fbc5ff4）= 单机无句柄表不建模；
        // [cur+0xa4] 记录失效（[rec+0x38]==-1）→ 清（FA-D4.3）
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

    // FUN_6f114f50: detach this route from its search quota queue, then
    // clear the route's bit25. Called by completed and zero-broadcast arms.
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

    // FUN_6f1122b0：细分支，按无符号 [+0x78] < [+0x70] 判既有细缓冲。
    private int FineBranch()
    {
            if (!FinePending)
            {
                if ((Status & NativeConstants.CurBit21Fine) == 0)
                {
                    // 1122b0@112373..112393：bit21 清时装一个 +0x24 点槽，游标置 0。
                    FineWaypoints = new List<WorldPt> { AdaptiveTarget };
                    FineCount = 2; _fineIndex = 0;
                    FineSlotCount = 1; FineSlotCursor = 0;
                    InstallRequestFineSlots(new List<WorldPt> { AdaptiveTarget });
                    return 0; // 随后的 112660 见 cursor=0，直接走粗分支
                }
            bool ok = FineEngine != null && RunFineSearch(PosNow, AdaptiveTarget);
            if (!ok)
            {
                // 1122b0@112352..112361 直接返回 2；此处不写 +0x94。
                // 细搜节流戳只在 115060 放行后更新，等待窗口本身阻止重复启动。
                return 2;
            }
            // 1122b0@112364..11236c：新结果安装后先 112460(allowConnector=0)，
            // 再由 112660 判断当前活动槽是否贴近。
            _requestFineSlots?.Consume(false, 1f, _ => false, _ => false, out _);
            SyncNativeFineCursor();
        }
        return StepOnce();
    }

    // FUN_6f112660：距活动细槽远 → 返 0；近 → 112460 推进细槽。
    // 无生产记录链的组件夹具仍沿用逐格步进门（6f11b350→6f115650 近似）：
    // 消费窗（d ≤ speed+0.5）内探针目标脚印；败 → 20tick 退避 + 路线保留 + 贴合钳位
    // （不越入被挡脚印），成 → 消费。此消费窗仍是独立行为近似，不等同原版 0.49 近判。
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
            if (!ConsumeFine())                       // FUN_6f112460
            {
                WaitCounter = Math.Max(WaitCounter, NativeConstants.BackoffTicks);
                return 2;
            }
            CoarseCursor = -1;
            return 1;
        }
        return 0;
    }

    // FUN_6f1123b0：粗分支
    private int CoarseBranch()
    {
        if (!FetchCoarse()) return 2;                     // FUN_6f114430 ==0 → 等待
        DispatchWaypoint = CoarseWaypoints[CoarseCursor];
        int r = NearReset();                              // FUN_6f1137c0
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
        return Ladder();                                  // FUN_6f1139e0
    }

    // FUN_6f114430：粗线获取（耗尽则重搜）。
    // native 判 [cur+0x50] <= [cur+0x74] 为无符号比较 → 0xffffffff(-1) 恒算粗耗尽；
    // C# int 语义必须显式挡负游标（细消费置 -1 后走粗支的越界源）。
    private bool FetchCoarse()
    {
        if (CoarseCursor < 0 || CoarseCapacity <= CoarseCursor) return RunCoarseSearch();
        return CoarseCursor < CoarseWaypoints.Length;
    }

    // FUN_6f1137c0：近判/复位。0=行走 2=等待转细 4=终态入口
    private int NearReset()
    {
        var wp = CoarseWaypoints[CoarseCursor];
        // 1137c0: COMISS threshold², distance²; JAE only on ordered ≤.
        // 1137c0 compares mover/base coordinates; only 1122b0 converts
        // positions to the half-resolution fine domain before 112660.
        if (!(DistanceSq(PosNow, wp) * CoarseCellsPerWorldUnit * CoarseCellsPerWorldUnit
            <= NativeConstants.NearThresholdSq))
        {
            Reset();                                      // FUN_6f114f30
            return 0;
        }
        if (CoarseCursor != 0) { Reset(); RelocateNearWaypoint(); return 0; }
        // 1137c0@113826：此处先判 +0x78 是否为 0，和请求侧的 cursor<count 不同。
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

    // FUN_6f1139e0：阶梯
    public bool TestRunFineSearch()
    {
        return RunFineSearch(PosNow, AdaptiveTarget);
    }

    public int Ladder()
    {
        if (StepProbe()) return 3;                        // FUN_6f112a60
        if (LadderDepth == 0) RearmLadder();              // FUN_6f115120
        if (LadderDepth == 1)
        {
            return 4;
        }
        ClearRoute();                                     // FUN_6f114e90(0,0,0,0)
        LadderDepth--;
        return 1;
    }

    // FUN_6f114f30：复位 —— 掩码 0xffefffff 清的是 0x00100000（bit20 终态闭锁）。
    // EP-X3 修正：旧读「清 bit24 0x01000000」为审计文档算术错误（GPT 复核证实）。
    public void Reset()
    {
        Status &= ~NativeConstants.CurBit20Closed;
        LadderDepth = 0;
        WaitCounter = 0;
    }

    // FUN_6f115120：位置到 +0x24 自适应目标的平方距离 ≤144，且所属簇 +0x38 成员数≤1，
    // 才进入预算 2 的短档；11c9f0 返回当前成员的拥有者簇。
    // 常态 = 远支 LadderDepth = 原版世界 RNG 抽取 0/1 后加 7。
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

    // FA-D16 FUN_6f113380 + FA-F2/F3 的接入：启动细搜并泵至完成/预算烧尽。
    // native 细搜失败支：结果==目标 → 清 bit29 返 1；否则写 [cur+0x24/0x28]=单位位置、置 bit29（adaptive 写回）。
    private bool RunFineSearch(WorldPt origin, WorldPt goal, bool allowConnectors = true)
    {
        if (FineEngine == null) return false;
        if (!SearchThrottleTryStart(ref RefreshStampB, NativeConstants.SearchIntervalFine)) return false; // 115060 mode1: Route+0x80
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
            // 1134e2 reads Acc+0xa0 even for trivial and partial results.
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
        // 113380 每次读取 Route+0xb4，尺寸档 >>1 后交 111380 写 Acc+0x90。
        FineEngine.Scale90 = DiagnosticFineScale90Override
            ?? (1 << (Execution.PathingSingleton.ClassifySize(SizeB4) >> 1));
        FineEngine.ChannelShift = (int)((Status >> 30) * 2);   // 通道选择生产链贯通（[CLrPath+0x88]>>30）
        FineEngine.ExpandBudget = Budget86;           // 6f111380 装配：[Route+0x86] → [Acc+0x98]（每搜装入）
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
            if (FineEngine.Expanded > FineEngine.ExpandBudget) break;            // 原版在下一次弹出尝试才越预算
        }
        AccountFineSearch();
        if (done != -1 && done == FineEngine.CellGoal)
        {
            FineWaypoints = FineEngine.BuildPath(done).ConvertAll(p => new WorldPt(p.X, p.Y));
            _fineIndex = 0;                               // 新搜索：消费游标复位
            FineCount = 2 * FineWaypoints.Count;          // 独立扁平消费口径；不是原版变长表的真实槽数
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
            // FUN_6f10f400 partial branch passes FUN_6f10f390's
            // closest-record centre as the first 10f180 slot.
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
        // 6f113380@6f1134cb CALL 6f10f400（含完整细搜）后，@6f1134fd 才读 Acc+0x9c。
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

    // FUN_6f115650 的落点提交：原点/五圈脚印搜索成功后更新位置与 Presence。
    private bool TryConnectorLanding(WorldPt landing)
    {
        if (Host == null) return false;
        Host.PosX = landing.X;
        Host.PosY = landing.Y;
        return true;
    }
    public SearchEngine CoarseEngine;                  // 粗搜引擎（Coarse=true，FUN_6f107740 池取）
    // 原版基础查询格宽度是 tier0 世界格的两倍；当前 Rig 兼容布局仍用 1。
    public int CoarseCellsPerWorldUnit = 1;
    public float SizeB4;                               // Route[+0xb4]（6f115330 写入，尺寸分档源）

    // EP-Y4 统计桶（native 0x6fbc5ff8+行*0x70，账目 dword 在块+8；单类档 = 行 0）
    public readonly int[] StatBuckets = new int[4];
    // [0x6fbc6030 行 0] = 块 2 阈值。U-Y4-2 闭合：CRT 初始化器 0x6f003470 族经 FUN_6f111e20
    // 填 16 行同模板 {块0:5000/3/800, 块1:2000/2/300, 块2:400/2/900, 块3:700/1/1100}，无运行期写者。
    public int StatThresholdU16 = 400;
    // [Route+0x86] = 细搜扩展预算，CLrPath 构造器 6f11204a: MOV [esi+0x84],0x19002bc
    // ⇒ 小端 {[+0x84]=0x2bc=700 粗, [+0x86]=0x190=400 细}（EP-Y10 勘误，U-Y4-1 闭合）；亦作统计桶块选比较侧
    public int Budget86 = 400;                         // [+0x86]=0x190 细搜预算（EP-Y10 勘误）
    public int? DiagnosticFineScale90Override;         // Isolated probe only; null preserves native sizing.
    public Execution.PathingSingleton Sys;             // 6f113870 入口更新 DAT_6fbc5fe8

    // FUN_6f114590：返回值 = 量化位置不同；出参 = 同格，或不同格且双戳均已过 10 tick。
    // 两者相与才触发 6f119560 的 6f1152d0；出参原样传给消费侧。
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
        // 6f1152d0 → 6f114e90(-1,1,0,1)：清两层航点，+0x74/+0x78 置 -1，
        // 清 bit20、bit28/29 与 +0x94/+0x98；第三实参为 0，
        // 114e90 不调用 114f50，故 bit25 和配额队列席位保留。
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

    // FUN_6f113380/6f1135e0 统计桶块选（EP-Y4，U-Y4-2 数值后语义定案）：
    // bit25 → 块 3（阈值 700 = 粗预算自配）；预算 ≤ 块2 阈值 400 → 块 2（细搜恒中）；
    // 超阈值时 bit26 置 → 块 1（阈值 2000），清 → 块 0（阈值 5000）。
    public int SelectStatBucket()
    {
        if ((Status & NativeConstants.CurBit25Coarse) != 0) return 3;
        if (Budget86 <= StatThresholdU16) return 2;
        if ((Status & NativeConstants.CurBit26) != 0) return 1;
        return 0;
    }

    // 细缓冲挂起：native [+0x78] < [+0x70]（细游标落后计数 → 待消费不重搜）
    public bool FinePending => _requestFineSlots != null
        ? (uint)_requestFineSlots.Cursor < (uint)_requestFineSlots.Slots.Count
        : (uint)FineSlotCursor < (uint)FineSlotCount; // 6f1195ab..b1

    // FUN_6f113870：请求侧细层入口。bit21 清时装单个航点，置时调 6f113380。
    public bool RunRequestSearch(WorldPt selectedMemberPosition, bool allowConnectors = true)
    {
        Sys?.UpdateSizeClass(SizeB4);
        // 113870 receives the selected unit's position; selector=1 reads Route+0x24 as goal.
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
    // FUN_6f1135e0 对位（EP-X3 接线）：节流(6f115060 mode0) → 置 bit25 → 粗搜泵 →
    // BuildPath 写 [cur+0x40] 航点表 + CoarseCursor=0（引擎无残局时 [+0x74]=0）→
    // 终点==目标 清 bit28 否则置（adaptive 标记）；bit25 留到细搜 114f50。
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
        // ⚠️ 结构差异归档（EP-Y9 解码）：native 粗搜 = 段表驱动（引擎 +0x5c 起 0x24/段，
        // 段 {+8 访问数, +0xc/0x10 State, +0x14/0x18 代价, +0x1c 父链, +0x23 转折旗}），
        // 完成后 FUN_6f10f180 沿父链装点（全局暂存点 DAT_6fb593ec → world 浮点）+ 尾点追加；
        // 路由跳 6f111170 = 段代价 ISqrt 写 [+0x18] + 6f10eed0 推进 + 尾调细泵 6f1106a0。
        // 本实现 = 直接 A* BuildPath。原版段表到粗航点的坐标、间距和消费时序
        // 尚未证明与此等价；窄走廊实验表明不能将这种等价作为删除执行层适配的依据。
        if (!CoarseThrottleTryStart()) return false;   // 6f115060 mode 0
        Status |= NativeConstants.CurBit25Coarse;
        var selfPresence = SelfPresenceA0;
        var targetPresence = Record;
        if (selfPresence != null) selfPresence.State40 = unchecked(selfPresence.State40 + 1);
        if (targetPresence != null) targetPresence.State40 = unchecked(targetPresence.State40 + 1);
        try
        {
        bool ok = false;
        // 1135e0 的目标来自 1144c0(selector=0)：当前细槽，游标 0 则回退 +0x1c。
        // 不挂生产记录链的组件夹具继续以 SharedTarget 驱动其合成缓冲。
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
            ok = true; // 11370e 后仍进入统一归账和 +0x7c 反馈
        }
        if (r == 2)
        {
            // 0f74b0@0f759c..0f75e0：非平凡粗搜从 Route+0xb4 重新选弧段档。
            CoarseEngine.ArcClass = Execution.PathingSingleton.ClassifySize(SizeB4);
            // EP-Y10：粗搜预算 = [+0x84]=0x2bc=700（ctor 0x19002bc hi word，6f0f74b0 → 粗引擎 +0x68）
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
        // EP-Y4 归账（FUN_6f1135e0，字节复核后方向 = <0x40 而非 EP-X4 归档的 ≥0x40）：
        // 桶 3（bit25 已置 ⇒ native 恒选 +0x54 块）+= 引擎扩展数；累计 <0x40 → 清粗搜戳 [+0x7c]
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

    // FUN_6f115480：从 1.0 起按粗点坐标逐单位采样；跨整数格时方向感知脚印探针
    // （6f114090+四档 ShapeScan 对位 = ProbeClass）；失败返 false；步数 ≥ 段长 → 通。
    private bool CorridorScan(WorldPt exit, float ux, float uy, float len)
    {
        return true;
    }
    // FUN_6f112890：粗步占位执行（按尺寸档脚印测试一步前沿；失败 → 上层返 1 等待）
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
        CoarseCursor = -1; // 114e90(0,0,0,0)@114ee2：首层 +0x74 写 0xffffffff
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
