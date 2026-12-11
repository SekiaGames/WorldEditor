using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Pathing;

// NIpse::CProximityMap (vtable 0x6f960104, 基类 CBaseMap<CPmCell>) —— 细搜的寻路格网。
// RTTI 侧旁证: 同一格网类型出现在 CSiRequest<CProximityMap,K> / CSiDispatch<CProximityMap,K>,
// 即细搜 (hierarchical search) 的加速结构本体; 粗搜对侧是 CAcceleratorMap : CBaseMap<CPaCell>。
//
// 障碍三层载体 (对标 Game.dll pathing map, FUN_6f0f5100):
//   基础地形层 -> TerrainGrid 的 wpm 烘焙。
//   PathTex 层 -> 托管 TerrainGrid overlay 供应普通阻挡；原版 EP490
//                  使用 kind-1 对象记录，目标身份在该记录阻挡前检查。
//   单位层 -> Presence 双向链表 (原生 tag 0x01, 低 24 位链头)。
// 原生 entry 是 uint32 (高 8 位静态 + 低 24 位链头索引); 托管层的
// PathTex overlay 与原版记录链不是同形存储，身份早停由专用方环探针恢复。
// Waygate 连接层已抽到 CPaWarp (它只借用格载荷的 ConnectorId 字段)。

public sealed partial class CProximityMap : CBaseMap<CPmCell>
{
    readonly List<PresenceNode> _nodes;     // 节点池
    readonly Dictionary<UnitLegacy, PresenceRegistration> _unitNodes;

    readonly bool _exactCellGeometry;
    readonly HashSet<UnitLegacy> _dynamicAlongCandidates =
        new(64,ReferenceEqualityComparer.Instance);
    int _freeList = -1;                     // 空闲节点链头 (回收)
    int _jobId;                             // JobId 懒清理 (每次 A* 扫描 ++)

    struct PresenceNode
    {
        public int Prev;                    // 双向链前驱, -1 = 头
        public int Next;                    // 双向链后继, -1 = 尾
        public int CellIdx;                 // 所在格索引 (链头更新用)
        public UnitLegacy UnitLegacy;
        public uint PresenceMask;
        public long RecordSequence;
        public int JobId;                   // 上次检查的 jobId (-1 = 未初始化)
    }

    readonly struct PresenceRegistration
    {
        public readonly int[] Nodes;
        public readonly int Count;

        public PresenceRegistration(int[] Nodes, int Count)
        {
            this.Nodes = Nodes;
            this.Count = Count;
        }
    }

    public CProximityMap(TerrainGrid terrain) : base(terrain)
    {
        // In this bounded integer-aligned domain every original world/cell
        // conversion is exact in binary32. Fractional/large origins retain the
        // original floating-point conversion below.
        _exactCellGeometry=CellSize==32&&MathF.Abs(OriginX)<=1048576f
            &&MathF.Abs(OriginY)<=1048576f&&OriginX%16f==0f&&OriginY%16f==0f;
        Array.Fill(Cells, new CPmCell { ChainHead = -1, ConnectorId = 0 });
        _nodes = new List<PresenceNode>();
        _unitNodes = new Dictionary<UnitLegacy, PresenceRegistration>();
    }


    internal bool HasActiveConnectors => CPaWarp.HasActiveConnectors(this);
    internal int ConnectorVersion { get; private set; }
    public World World;
    internal ET.EntityRef<ET.Scene> SceneRef;
    internal void NotifyConnectorChanged(PathingDirtyRegion region)
    {
        ConnectorVersion++;
        if (SceneRef.Entity is { } scene) ET.EventSystem.Instance.Publish(scene, new ET.OpenWC3.War3PathingConnectorChanged { Region = region });
    }

    public static MovementChannel ChannelOf(MovementType mt) => mt switch
    {
        MovementType.Foot or MovementType.Horse or MovementType.Hover => MovementChannel.Ground,
        MovementType.Fly => MovementChannel.Air,
        MovementType.Float => MovementChannel.Sea,
        MovementType.Amphibious => MovementChannel.Ground | MovementChannel.Sea,
        _ => MovementChannel.None,
    };

    // Game.dll: movement name -> 667c10 enum -> 668700(EDX=1/0).
    // Presence and route query are different masks; MovementChannel above is
    // retained for grouping/separation and is not a native mask value.
    public static uint DefaultPresenceMaskOf(MovementType mt)
        => PathingPresenceMasks.DefaultPresenceMaskOf(mt);

    public static uint DefaultQueryMaskOf(MovementType mt) => mt switch
    {
        MovementType.Foot or MovementType.Horse or MovementType.Hover => 2,
        MovementType.Fly => 4,
        MovementType.Float => 0x40,
        MovementType.Amphibious => 0x80,
        _ => 0,
    };

    static uint QueryMaskOf(MovementType mt, UnitLegacy self) =>
        self?.PathingQueryMask ?? DefaultQueryMaskOf(mt);

    // 托管静态查询 (基础地形 + 建筑 PathTex overlay)
    public bool IsStaticPathable(int cx, int cy, MovementType mt,UnitLegacy self=null)
    {
        if (!InBounds(cx, cy)) return false;
        if(self?.NativePathingQueryMask is uint mask)return _terrain.IsNativePathable(cx,cy,mask);
        return _terrain.IsPathable(cx, cy, mt);
    }

    bool IsBasePathable(int cx,int cy,MovementType mt,UnitLegacy self)=>
        self?.NativePathingQueryMask is uint mask?_terrain.IsNativePathable(cx,cy,mask,false)
            :_terrain.IsBasePathable(cx,cy,mt);

    // Opt-in navigation trace: report the actual cell chain and baked/static
    // result at one frame without changing query stamps or occupancy state.
    internal object TraceCell(int cx, int cy, MovementType mt, UnitLegacy requester)
    {
        var records = new List<object>();
        if (InBounds(cx, cy))
            for (int node = Cells[IndexOf(cx, cy)].ChainHead;
                 node != -1; node = _nodes[node].Next)
            {
                var entry = _nodes[node];
                records.Add(new {
                    id = entry.UnitLegacy?.SimulationId,
                    mask = entry.PresenceMask,
                    alive = entry.UnitLegacy?.Alive,
                    pathing = entry.UnitLegacy?.PathingEnabled,
                    movingFiltered = entry.UnitLegacy?.MovingPresenceFilteredForPlanning,
                    requestFiltered = entry.UnitLegacy?.RequestPresenceFilteredForPlanning,
                    blocksRequester = entry.UnitLegacy != requester
                        && (entry.PresenceMask & QueryMaskOf(mt, requester)) != 0
                        && requester?.State.Is(StateModType.DisableUnitCollision) != true
                        && UnitBlocksPathing(entry.UnitLegacy, requester),
                });
            }
        return new { x = cx, y = cy,
                     staticPathable = IsStaticPathable(cx, cy, mt,requester),
                     records };
    }

    // 普通阻挡查询：托管地形/PathTex 覆盖 + 单位 Presence 链。
    // 原版 PathTex 是对象记录；目标身份方环另由 PathTexRecordInRing 判定。
    // ⚠️ 已登记差距 (对照矩阵 §4): 原生硬谓词写 ctx+0xd0 (被挡) 与 ctx+0xcc
    // (命中 +0xa8 关注对象) 两个查询上下文副作用, 并另有 +0xa4 查询掩码设置器
    // 链 (FUN_6f0f5b30, WP4 P1/P4)。本作无查询上下文对象, 其"命中即早停"语义
    // 由 CLrPathingSys._contactHit 近似。
    public bool IsBlocked(int cx, int cy, MovementType mt, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore = null, IReadOnlySet<UnitLegacy> forceOccupancy = null)
    {
        if (!InBounds(cx, cy)) return true;
        if (mt == MovementType.Foot && ignore == null && forceOccupancy == null
            && TryProbeNativePathTexCell(cx,cy,mt,self,0,out var native))
            return native.Blocked;
        if (mt == MovementType.Foot && ignore == null && forceOccupancy == null
            && self?.State.Is(StateModType.DisableUnitCollision) != true
            && TryProbeNativePresenceCell(cx,cy,mt,self,null,false,
                out native))
            return native.Blocked;
        if (!IsStaticPathable(cx, cy, mt,self)) return true;
        uint searcher = QueryMaskOf(mt, self);
        if (searcher == 0) return false;
        // Ghost/Aeth 的执行碰撞已经忽略单位层；规划层必须使用相同状态。
        // Game.dll FUN_6f0f5100 也会在通道相交前过滤 Presence 的活动/状态位。
        if (self?.State.Is(StateModType.DisableUnitCollision) == true) return false;
        int node = Cells[IndexOf(cx, cy)].ChainHead;
        while (node != -1)
        {
            var n = _nodes[node];
            // forceOccupancy: 物理 AABB 挡住过自己的单位无视 moving 过滤直接
            // 视为占用——量化格与连续 AABB 的缝隙会让 A* 反复装回"格不占、
            // 物理挡"的直线, 重寻烧光预算(硬碰撞架构的绕行必须绕开它)。
            if (n.UnitLegacy != self && (ignore == null || !ignore.Contains(n.UnitLegacy))
                && (n.PresenceMask & searcher) != 0
                && (forceOccupancy != null && forceOccupancy.Contains(n.UnitLegacy)
                    || UnitBlocksPathing(n.UnitLegacy, self)))
                return true;
            node = n.Next;
        }
        return false;
    }

    static bool UnitBlocksPathing(UnitLegacy u, UnitLegacy self) => u != null && u.Alive
        && u.PathingEnabled
        // FUN_6f10ce30 sets Presence 0x20000000 for an installed positive
        // velocity; FUN_6f0f5100 excludes it from normal local path queries.
        // This is global moving occupancy, unlike the request-evaluation-only
        // 0x40000000 state below. Physical collision is not disabled.
        && !u.MovingPresenceFilteredForPlanning
        // Native sets the Presence bit only inside one FUN_6f1189a0 request
        // evaluation. The membership of that request is decided by
        // FUN_6f5dd3d0 = equal command handle pair ([unit+0x240/+0x244],
        // -1 = none; EP144 P9) + exactly equal normalized order point
        // ((order point - map origin) / 32, float equality, not integer cell;
        // EP145 P3/P4) + cluster size < 12 (CMoveReq +0x38). It is NOT a
        // group handle. The managed batch premarks several requests before
        // their cursors run, unlike native's request-local marking window.
        // Restrict observation to actual request membership to prevent those
        // simultaneous marks leaking across the 12-member boundary. This is
        // a scheduling adapter, not an extra condition in native 0f5100.
        // ShareMovementRequest also handles independent JASS orders whose
        // MoveReqId remains -1; equality of that sentinel is not membership.
        && !u.State.Is(StateModType.DisableUnitCollision);

    // FUN_6f0f5100 的 this+0xd4=1 查询模式：移动中(0x20000000)/请求期(0x40000000)
    // 过滤的 Presence 也算阻挡。FUN_6f11b5d0 消费，供 CPoSeparate 位置提交的
    // 合法点校验 (FUN_6f11c6f0)。
    public bool IsFootprintBlockedInclusive(Vec2 position, MovementType mt,
        float collisionSize, UnitLegacy self, Func<UnitLegacy, bool> ignoreUnit = null)
    {
        int cells = Footprint.PathingCells(collisionSize);
        Vec2 offset = Footprint.CenterOffset(cells);
        float half = cells * CellSize * 0.5f;
        // Use the same cell-anchored footprint as TerrainGrid.Clearance.
        // Anchoring at the raw subcell coordinate shifts the sampled square
        // into the previous cells and can omit the unit's own blocked cell.
        // PoSeparate then approves a push into terrain that A* cannot leave.
        int minX = CellX(WorldX(CellX(position.X)) + offset.X - half);
        int minY = CellY(WorldY(CellY(position.Y)) + offset.Y - half);
        for (int y = 0; y < cells; y++)
        for (int x = 0; x < cells; x++)
        {
            int cellX = minX + x, cellY = minY + y;
            if (!IsStaticPathable(cellX, cellY, mt,self)) return true;
            uint searcher = QueryMaskOf(mt, self);
            if (searcher != 0
                && self?.State.Is(StateModType.DisableUnitCollision) != true
                && InBounds(cellX, cellY))
            {
                int node = Cells[cellY * Width + cellX].ChainHead;
                while (node != -1)
                {
                    var n = _nodes[node];
                    if (n.UnitLegacy != self && (n.PresenceMask & searcher) != 0
                        && n.UnitLegacy is { Alive: true, PathingEnabled: true }
                        && !n.UnitLegacy.State.Is(StateModType.DisableUnitCollision)
                        && (ignoreUnit == null || !ignoreUnit(n.UnitLegacy)))
                        return true;
                    node = n.Next;
                }
            }
        }
        return false;
    }

    // FUN_6f11c7d0 supplies a degenerate point rectangle to 6f0f6940.
    // 041c60 converts it to one cell, independent of footprint tier. Side 2
    // (0f7ce0) starts after the top-left corner and visits each perimeter cell once.
    // Native instruction comparison and remaining callback gaps: EP67.
    public Vec2 FindNearestLegalPointInclusive(UnitLegacy self, Vec2 desired, int maxRings,
        Func<Vec2, bool> extraCheck = null, Func<UnitLegacy, bool> ignoreUnit = null)
    {
        return TryFindNearestLegalPointInclusive(self, desired, maxRings,
            out Vec2 resolved, extraCheck, ignoreUnit) ? resolved : desired;
    }

    // Unlike the legacy position-only API, false cannot be mistaken for a
    // successful exact-point match. Position submission must consume this bit.
    public bool TryFindNearestLegalPointInclusive(UnitLegacy self, Vec2 desired, int maxRings,
        out Vec2 resolved, Func<Vec2, bool> extraCheck = null,
        Func<UnitLegacy, bool> ignoreUnit = null)
    {
        resolved = desired;
        MovementType mt = self.MovementType;
        float collisionSize = self.CollisionSize;
        if (!IsFootprintBlockedInclusive(desired, mt, collisionSize, self, ignoreUnit)
            && (extraCheck?.Invoke(desired) ?? true))
            return true;
        int baseX = CellX(desired.X), baseY = CellY(desired.Y);
        for (int ring = 1; ring <= maxRings; ring++)
        {
            for (int side = 0; side < 4; side++)
            for (int step = 1; step <= 2 * ring; step++)
            {
                int cellX = side switch
                {
                    0 => baseX - ring + step,
                    1 => baseX + ring,
                    2 => baseX + ring - step,
                    _ => baseX - ring,
                };
                int cellY = side switch
                {
                    0 => baseY - ring,
                    1 => baseY - ring + step,
                    2 => baseY + ring,
                    _ => baseY + ring - step,
                };
                Vec2 candidate = new(WorldX(cellX), WorldY(cellY));
                if (!IsFootprintBlockedInclusive(candidate, mt, collisionSize, self, ignoreUnit)
                    && (extraCheck?.Invoke(candidate) ?? true))
                {
                    resolved = candidate;
                    return true;
                }
            }
        }
        return false;
    }

    // footprint 覆盖格是否任一被动态单位阻挡 (供 A* 邻居合法性检查)
    public bool IsFootprintBlocked(int cx, int cy, MovementType mt, float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore = null)
    {
        int cells = Footprint.PathingCells(collisionSize);
        var offset = Footprint.CenterOffset(cells);
        float centerX = WorldX(cx) + offset.X;
        float centerY = WorldY(cy) + offset.Y;
        float half = cells * CellSize * 0.5f;
        int cx0 = CellX(centerX - half), cy0 = CellY(centerY - half);
        for (int dy = 0; dy < cells; dy++)
        for (int dx = 0; dx < cells; dx++)
            if (IsBlocked(cx0 + dx, cy0 + dy, mt, self, ignore)) return true;
        return false;
    }

    // FUN_6f0f5460: 顺时针遍历以 (cx,cy) 为参考、起点 (cx-ring, cy-ring)、边长
    // span 的方环, 逐格按 FUN_6f0f5100 单格语义置位阻挡位。位序: 顶行 span 位、
    // 右列 span-1 位、底行逆序 span-1 位、左列逆序 span-2 位 (共 4*span-4 位)。
    // A* 分档邻域判定 (FUN_6f0f7ff0..FUN_6f0f8370) 消费该掩码: 移动方向的前沿
    // 弧段全清才放行, 站位格本身不做整块 footprint 校验。
    internal uint BlockMaskRing(int cx, int cy, int ring, int span, MovementType mt,
        UnitLegacy self, IReadOnlySet<UnitLegacy> ignore, IReadOnlySet<UnitLegacy> forceOccupancy = null)
        => BlockMaskRing(cx, cy, ring, span, mt, self, ignore, forceOccupancy,
            null, null, 0);

    // 带 memo 变体: 单次搜索内 (x,y) 的阻挡判定输入恒定 (presence 只在
    // commit 阶段变化), 相邻节点的环大量重叠, 按调用方提供的搜索戳记复用。
    internal uint BlockMaskRing(int cx, int cy, int ring, int span, MovementType mt,
        UnitLegacy self, IReadOnlySet<UnitLegacy> ignore, IReadOnlySet<UnitLegacy> forceOccupancy,
        byte[] memo, int[] memoStamps, int stamp)
    {
        uint mask = 0, bit = 1;
        int left = cx - ring, top = cy - ring;
        int right = left + span - 1, bottom = top + span - 1;
        // 循环不变量提到循环外: 通道与自身碰撞豁免每次环查询只判一次。
        uint channel = QueryMaskOf(mt, self);
        bool selfIgnoresUnits =
            self?.State.Is(StateModType.DisableUnitCollision) == true;
        bool Blocked(int x,int y)
        {
            if (memo != null && (uint)x < (uint)Width && (uint)y < (uint)Height)
            {
                int idx = y * Width + x;
                if (memoStamps[idx] == stamp) return memo[idx] != 0;
                bool blocked = IsBlockedForCurrentJob(x,y,mt,channel,
                    self,ignore,selfIgnoresUnits,forceOccupancy);
                memoStamps[idx] = stamp;
                memo[idx] = blocked ? (byte)1 : (byte)0;
                return blocked;
            }
            return IsBlockedForCurrentJob(x,y,mt,channel,
                self,ignore,selfIgnoresUnits,forceOccupancy);
        }
        for (int x = left; x <= right; x++) { if (Blocked(x, top)) mask |= bit; bit <<= 1; }
        for (int y = top + 1; y <= bottom; y++) { if (Blocked(right, y)) mask |= bit; bit <<= 1; }
        for (int x = right - 1; x >= left; x--) { if (Blocked(x, bottom)) mask |= bit; bit <<= 1; }
        for (int y = bottom - 1; y >= top + 1; y--) { if (Blocked(left, y)) mask |= bit; bit <<= 1; }
        return mask;
    }

    // FUN_6f0f5460 -> FUN_6f0f5100: the coarse ring records a match with
    // Sys+0xa8 while probing its perimeter. The static cell word is checked
    // before the record chain. An earlier blocking record ends that cell probe
    // before it can reach the target record.
    internal bool ContactRecordInRing(int cx, int cy, int ring, int span,
        MovementType mt, UnitLegacy target, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore,
        IReadOnlySet<UnitLegacy> forceOccupancy)
    {
        if (target == null || !target.Alive || !target.PathingEnabled)
            return false;
        if (!_unitNodes.TryGetValue(target, out PresenceRegistration registration))
            return false;
        int left = cx - ring, top = cy - ring;
        int right = left + span - 1, bottom = top + span - 1;
        uint searcher = QueryMaskOf(mt, self);
        bool selfIgnoresUnits =
            self?.State.Is(StateModType.DisableUnitCollision) == true;
        for (int i = 0; i < registration.Count; i++)
        {
            PresenceNode node = _nodes[registration.Nodes[i]];
            int x = node.CellIdx % Width, y = node.CellIdx / Width;
            if (x < left || x > right || y < top || y > bottom
                || (x != left && x != right && y != top && y != bottom)
                || !IsBasePathable(x,y,mt,self))
                continue;
            if (ignore == null && forceOccupancy == null && !selfIgnoresUnits
                && TryProbeNativePathTexCell(x,y,mt,self,0,target,
                    out var native))
            {
                if (native.HitFocus) return true;
                continue;
            }
            if (ignore == null && forceOccupancy == null && !selfIgnoresUnits
                && TryProbeNativePresenceCell(x,y,mt,self,target,false,
                    out native))
            {
                if (native.HitFocus) return true;
                continue;
            }
            if (!IsStaticPathable(x,y,mt,self)) continue;
            for (int entryId = Cells[node.CellIdx].ChainHead; entryId != -1;
                 entryId = _nodes[entryId].Next)
            {
                PresenceNode entry = _nodes[entryId];
                if (ReferenceEquals(entry.UnitLegacy, target)) return true;
                if (searcher != 0 && !selfIgnoresUnits
                    && entry.UnitLegacy != self
                    && (ignore == null || !ignore.Contains(entry.UnitLegacy))
                    && (entry.PresenceMask & searcher) != 0
                    && (forceOccupancy?.Contains(entry.UnitLegacy) == true
                        || UnitBlocksPathing(entry.UnitLegacy, self)))
                    break;
            }
        }
        return false;
    }

    // EP490: a PathTex kind-1 pixel is a chain record in the original base
    // grid. Its own obstruction does not prevent the identity early-stop;
    // only the static high byte is tested before the record chain. Managed
    // overlays supply ordinary obstruction, so inspect the underlying terrain
    // here and use the target's actual unwalkable pixels as record positions.
    internal bool PathTexRecordInRing(int cx,int cy,int ring,int span,
        MovementType mt,CPathingFootprint target,UnitLegacy self)
    {
        if(target==null)return false;
        int left=cx-ring,top=cy-ring;
        int right=left+span-1,bottom=top+span-1;
        bool Match(int x,int y)
        {
            if(!InBounds(x,y)||!target.HasUnwalkableRecord(this,x,y))return false;
            if(target.OverlayHandle!=0
                &&TryProbeNativePathTexCell(x,y,mt,self,target.OverlayHandle,null,
                    out var native,targetIdentityOnly:true))
                return native.HitFocus;
            return IsBasePathable(x,y,mt,self)
                &&!IsStaticPathable(x,y,mt,self)
                &&_terrain.PathTexTargetRecordVisible(x,y,target.OverlayHandle);
        }
        for(int x=left;x<=right;x++)if(Match(x,top))return true;
        for(int y=top+1;y<=bottom;y++)if(Match(right,y))return true;
        for(int x=right-1;x>=left;x--)if(Match(x,bottom))return true;
        for(int y=bottom-1;y>=top+1;y--)if(Match(left,y))return true;
        return false;
    }

    // Diagnostic companion to BlockMaskRing; use only behind NavigationTrace.
    // Pure data read: it does not write the per-cell query cache, so it cannot
    // change what a later search sees.
    internal bool TryDescribeCell(int cx, int cy, MovementType mt, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore, out bool coreBlocked, out string occupants)
    {
        coreBlocked = false;
        occupants = "";
        if (!InBounds(cx, cy)) return false;
        coreBlocked = IsBlockedCore(cx, cy, mt,
            QueryMaskOf(mt, self), self, ignore,
            self?.State.Is(StateModType.DisableUnitCollision) == true);
        var names = new List<string>();
        for (int node = Cells[IndexOf(cx, cy)].ChainHead; node != -1; node = _nodes[node].Next)
        {
            PresenceNode entry = _nodes[node];
            names.Add(entry.UnitLegacy == null
                ? $"null:0x{entry.PresenceMask:x}"
                : $"{entry.UnitLegacy.SimulationId}@{entry.UnitLegacy.Pos}:"
                    + $"p{entry.UnitLegacy.PlayerId}:m{entry.PresenceMask:x}");
        }
        occupants = string.Join(',', names);
        return true;
    }

    // Diagnostic companion to BlockMaskRing; use only behind NavigationTrace.
    // Reports which units' Presence blocks this cell for the given searcher, plus
    // the terrain verdict. Pure read: it does not write the job cache.
    internal void DescribeCellBlockers(int cx, int cy, MovementType mt, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore, List<UnitLegacy> owners, out bool staticBlocked)
    {
        owners.Clear();
        staticBlocked = !IsStaticPathable(cx, cy, mt,self);
        if (!InBounds(cx, cy)) return;
        uint searcher = QueryMaskOf(mt, self);
        bool selfIgnoresUnits =
            self?.State.Is(StateModType.DisableUnitCollision) == true;
        if (searcher == 0 || selfIgnoresUnits) return;
        for (int node = Cells[IndexOf(cx, cy)].ChainHead; node != -1;
            node = _nodes[node].Next)
        {
            PresenceNode entry = _nodes[node];
            if (entry.UnitLegacy != self && (ignore == null || !ignore.Contains(entry.UnitLegacy))
                && (entry.PresenceMask & searcher) != 0
                && UnitBlocksPathing(entry.UnitLegacy, self)) owners.Add(entry.UnitLegacy);
        }
    }
    internal IReadOnlyList<UnitLegacy> BlockingUnitsInRing(int cx, int cy, int ring, int span,
        MovementType mt, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore,
        IReadOnlySet<UnitLegacy> forceOccupancy)
    {
        var result = new List<UnitLegacy>();
        var seen = new HashSet<UnitLegacy>(ReferenceEqualityComparer.Instance);
        uint searcher = QueryMaskOf(mt, self);
        int left = cx - ring, top = cy - ring;
        int right = left + span - 1, bottom = top + span - 1;
        void Collect(int x, int y)
        {
            if (!InBounds(x, y)) return;
            for (int node = Cells[IndexOf(x, y)].ChainHead; node != -1; node = _nodes[node].Next)
            {
                var entry = _nodes[node];
                UnitLegacy unit = entry.UnitLegacy;
                if (unit == self || ignore?.Contains(unit) == true
                    || (entry.PresenceMask & searcher) == 0
                    || !(forceOccupancy?.Contains(unit) == true || UnitBlocksPathing(unit, self))
                    || !seen.Add(unit)) continue;
                result.Add(unit);
            }
        }
        for (int x = left; x <= right; x++) Collect(x, top);
        for (int y = top + 1; y <= bottom; y++) Collect(right, y);
        for (int x = right - 1; x >= left; x--) Collect(x, bottom);
        for (int y = bottom - 1; y >= top + 1; y--) Collect(left, y);
        return result;
    }

    bool IsBlockedForCurrentJob(int cx,int cy,MovementType mt,
        uint searcher,UnitLegacy self,IReadOnlySet<UnitLegacy> ignore,
        bool selfIgnoresUnits,IReadOnlySet<UnitLegacy> forceOccupancy=null)
    {
        if(!InBounds(cx,cy))return true;
        int index=IndexOf(cx,cy);
        if(Cells[index].QueryJob==_jobId)return Cells[index].QueryBlocked;
        bool blocked=IsBlockedCore(cx,cy,mt,searcher,self,ignore,selfIgnoresUnits,
            forceOccupancy);
        Cells[index].QueryJob=_jobId;
        Cells[index].QueryBlocked=blocked;
        return blocked;
    }

    bool IsBlockedCore(int cx, int cy, MovementType mt, uint searcher,
        UnitLegacy self, IReadOnlySet<UnitLegacy> ignore, bool selfIgnoresUnits,
        IReadOnlySet<UnitLegacy> forceOccupancy = null)
    {
        // Callers already select the canonical request mask before visiting cells.
        if (mt == MovementType.Foot && ignore == null && forceOccupancy == null
            && !selfIgnoresUnits
            && TryProbeNativePathTexCell(cx,cy,mt,self,0,out var native))
            return native.Blocked;
        if (mt == MovementType.Foot && ignore == null && forceOccupancy == null
            && !selfIgnoresUnits
            && TryProbeNativePresenceCell(cx,cy,mt,self,null,false,
                out native))
            return native.Blocked;
        if (!IsStaticPathable(cx, cy, mt,self)) return true;
        if (searcher == 0 || selfIgnoresUnits) return false;
        int node = Cells[IndexOf(cx, cy)].ChainHead;
        while (node != -1)
        {
            var n = _nodes[node];
            // forceOccupancy: 物理 AABB 挡过自己的单位无视 moving 过滤直接占用
            // (量化/连续缝隙下普通重寻会反复装回"格不占、物理挡"的路线)。
            if (n.UnitLegacy != self && (ignore == null || !ignore.Contains(n.UnitLegacy))
                && (n.PresenceMask & searcher) != 0
                && (forceOccupancy != null && forceOccupancy.Contains(n.UnitLegacy)
                    || UnitBlocksPathing(n.UnitLegacy, self)))
                return true;
            node = n.Next;
        }
        return false;
    }

    // 只检查动态 Presence，供已由静态分层金字塔判定可走性的边界节点使用。
    // 静态阻挡格不能通过 IsBlocked 的合并结果反推 Presence，因此先跳过它们。
    internal bool IsDynamicFootprintBlocked(int cx, int cy, MovementType mt,
        float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore = null)
    {
        int cells = Footprint.PathingCells(collisionSize);
        Vec2 offset = Footprint.CenterOffset(cells);
        float centerX = WorldX(cx) + offset.X;
        float centerY = WorldY(cy) + offset.Y;
        float half = cells * CellSize * 0.5f;
        int minX = CellX(centerX - half), minY = CellY(centerY - half);
        for (int y = 0; y < cells; y++)
        for (int x = 0; x < cells; x++)
        {
            int cellX = minX + x, cellY = minY + y;
            if (IsStaticPathable(cellX, cellY, mt,self)
                && IsBlocked(cellX, cellY, mt, self, ignore))
                return true;
        }
        return false;
    }

    // CLrPathingAcc 的 2x2 边界辅助函数把分层节点坐标当作占位的
    // 最小格坐标：FUN_6f10fac0 例如检查 (x+1,y)/(x,y+1)/(x+1,y+1)，
    // 而 (x,y) 已由 FUN_6f10ed40 判定。
    internal bool IsStaticAnchorFootprintBlocked(int cx, int cy,
        MovementType mt, int cells)
    {
        for (int y = 0; y < cells; y++)
        for (int x = 0; x < cells; x++)
            if (!IsStaticPathable(cx + x, cy + y, mt))
                return true;
        return false;
    }

    // 几何 footprint 覆盖格是否触及指定单位。粗搜目标记录早停由
    // ContactRecordInRing 按原版方环和静态格门槛处理。
    public bool FootprintTouchesUnit(int cx, int cy, float collisionSize, UnitLegacy target)
    {
        if (target == null) return false;
        int cells = Footprint.PathingCells(collisionSize);
        var offset = Footprint.CenterOffset(cells);
        float half = cells * CellSize * 0.5f;
        int cx0 = CellX(WorldX(cx) + offset.X - half), cy0 = CellY(WorldY(cy) + offset.Y - half);
        for (int dy = 0; dy < cells; dy++)
        for (int dx = 0; dx < cells; dx++)
        {
            int x = cx0 + dx, y = cy0 + dy;
            if (!InBounds(x, y)) continue;
            int node = Cells[y * Width + x].ChainHead;
            while (node != -1)
            {
                var n = _nodes[node];
                if (ReferenceEquals(n.UnitLegacy, target)) return true;
                node = n.Next;
            }
        }
        return false;
    }

    // 沿线视线检查 (对标 FUN_6f115480): 步长 1 格, 只在跨入新格时校验 footprint,
    // 对角跨入还要验两侧轴向格 —— 必须与 A* 邻域判定用同一套禁穿角语义。
    // 旧实现是均匀采样且不验穿角, 比 A*/移动判定宽松, 会把"斜穿对角缝隙"判成可通,
    // 于是视线拉绳会拉到一个实际走不到的点, 单位卡住后反复挂起。
    public bool IsBlockedAlong(float startX, float startY, float endX, float endY,
        MovementType mt, float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore = null)
    {
        if (ChannelOf(mt) == MovementChannel.None) return false;
        if (IsGridTraversalBlocked(startX, startY, endX, endY, mt,
                collisionSize, self, ignore, staticOnly: false))
            return true;
        return IsDynamicBlockedAlongExact(new Vec2(startX, startY),
            new Vec2(endX, endY), mt, collisionSize, self, ignore);
    }

    internal bool IsDynamicBlockedAlongExact(Vec2 start, Vec2 end, MovementType mt,
        float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore,
        bool stationaryOnly = false)
    {
        uint searcher = QueryMaskOf(mt, self);
        if (searcher == 0
            || self?.State.Is(StateModType.DisableUnitCollision) == true)
            return false;

        // 离散 footprint cell 足够服务 A* 节点，但 LOS 拉绳必须和执行层的
        // swept AABB 完全一致，否则会把绕行路径重新拉直穿过两个采样点之间
        // 的单位。沿线从 Presence 链收集候选，再做同一个连续几何判定。
        HashSet<UnitLegacy> candidates=_dynamicAlongCandidates;
        candidates.Clear();
        Vec2 delta = end - start;
        float distance = delta.Length;
        int samples = Math.Max(1, (int)MathF.Ceiling(distance / CellSize));
        int radius = Footprint.CellRadius(collisionSize)
            + Footprint.CellRadius(48f);
        for (int sample = 0; sample <= samples; sample++)
        {
            float t = sample / (float)samples;
            int centerX = CellX(start.X + delta.X * t);
            int centerY = CellY(start.Y + delta.Y * t);
            for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                int cx = centerX + dx, cy = centerY + dy;
                if (!InBounds(cx, cy)) continue;
                int node = Cells[cy * Width + cx].ChainHead;
                while (node != -1)
                {
                    UnitLegacy candidate = _nodes[node].UnitLegacy;
                    if (candidate != self && candidate != null
                        && (ignore == null || !ignore.Contains(candidate))
                        && candidates.Add(candidate)
                        && (candidate.PathingPresenceMask & searcher) != 0
                        && UnitBlocksPathing(candidate, self)
                        && Footprint.SweptOverlaps(start, end, collisionSize,
                            candidate.Pos, candidate.CollisionSize))
                        return true;
                    node = _nodes[node].Next;
                }
            }
        }
        return false;
    }

    // 只检查地形 + 已烘焙的建筑/PathTex，故意忽略动态 Presence。
    // 用于判断预算耗尽的部分粗路径是否正把单位带向悬崖/静态墙。
    public bool IsStaticBlockedAlong(Vec2 start, Vec2 end, MovementType mt,
        float collisionSize)
    {
        if (ChannelOf(mt) == MovementChannel.None) return false;
        return IsGridTraversalBlocked(start.X, start.Y, end.X, end.Y, mt,
            collisionSize, null, null, staticOnly: true);
    }

    // 115480 samples one coarse pathing cell at a time, only while step <
    // segment length. A diagonal sample tests its native tier side cells even
    // when a continuous DDA crossed the two axes at different times.
    internal bool IsNativeStaticRopeBlockedAlong(Vec2 start, Vec2 end,
        MovementType mt, float collisionSize)
        => IsNativeRopeBlockedAlong(start, end, mt, collisionSize, null, null,
            staticOnly: true);

    // 115480 uses the same directional cell probes with the current
    // 114090 Presence query installed by 114340. Keep the native sample
    // sequence for dynamic records as well as the static pyramid.
    internal bool IsNativeRopeBlockedAlong(Vec2 start, Vec2 end,
        MovementType mt, float collisionSize, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore, bool staticOnly = false)
    {
        if (ChannelOf(mt) == MovementChannel.None) return false;
        Vec2 delta = end - start;
        float length = delta.Length;
        if (length <= CellSize) return false;
        Vec2 direction = delta * (1f / length);
        int previousX = CellX(start.X), previousY = CellY(start.Y);
        int tier = Footprint.FpLevel(collisionSize);
        for (float step = CellSize; step < length; step += CellSize)
        {
            int x = CellX(start.X + direction.X * step);
            int y = CellY(start.Y + direction.Y * step);
            if (x == previousX && y == previousY) continue;
            int movement = (x > previousX ? 2 : x < previousX ? 8 : 0)
                | (y > previousY ? 4 : y < previousY ? 1 : 0);
            if (!ExecutionEdgeOpen(x, y, movement, tier, mt, self, ignore,
                    staticOnly)) return true;
            previousX = x;
            previousY = y;
        }
        return false;
    }

    // FUN_6f115480 的格线消费必须枚举线段真正跨过的每一道 pathing-cell
    // 边界。固定每 32 世界单位采样会在任意起点处漏掉第一个不足 32 的跨格，
    // 造成拉绳判通而下一帧连续位移撞墙。这里用参数化 DDA；同时保留对角跨格
    // 必须验证两侧轴向格的原生禁穿角语义。
    bool IsGridTraversalBlocked(float startX, float startY, float endX, float endY,
        MovementType mt, float collisionSize, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore, bool staticOnly)
    {
        int cellX = CellX(startX), cellY = CellY(startY);
        int endCellX = CellX(endX), endCellY = CellY(endY);
        // 站位从不整块足迹校验 (FUN_6f115480 只在跨格时判定), 起始格按单格。
        if (!TraversalCellOpen(cellX,cellY,mt,self,ignore,staticOnly)) return true;
        if (cellX == endCellX && cellY == endCellY) return false;

        float dx = endX - startX, dy = endY - startY;
        int stepX = Math.Sign(dx), stepY = Math.Sign(dy);
        float tDeltaX = stepX == 0 ? float.PositiveInfinity
            : CellSize / MathF.Abs(dx);
        float tDeltaY = stepY == 0 ? float.PositiveInfinity
            : CellSize / MathF.Abs(dy);
        float boundaryX = _terrain.OriginX
            + (cellX + (stepX > 0 ? 1 : 0)) * CellSize;
        float boundaryY = _terrain.OriginY
            + (cellY + (stepY > 0 ? 1 : 0)) * CellSize;
        float tMaxX = stepX == 0 ? float.PositiveInfinity
            : (boundaryX - startX) / dx;
        float tMaxY = stepY == 0 ? float.PositiveInfinity
            : (boundaryY - startY) / dy;

        while (cellX != endCellX || cellY != endCellY)
        {
            if (tMaxX + 0.000001f < tMaxY)
            {
                cellX += stepX;
                tMaxX += tDeltaX;
                if (!ExecutionEdgeOpen(cellX,cellY,(stepX > 0 ? 2 : 8),
                        Footprint.FpLevel(collisionSize),mt,self,ignore,staticOnly))
                    return true;
                continue;
            }
            if (tMaxY + 0.000001f < tMaxX)
            {
                cellY += stepY;
                tMaxY += tDeltaY;
                if (!ExecutionEdgeOpen(cellX,cellY,(stepY > 0 ? 4 : 1),
                        Footprint.FpLevel(collisionSize),mt,self,ignore,staticOnly))
                    return true;
                continue;
            }

            int nextX = cellX + stepX;
            int nextY = cellY + stepY;
            int direction = (stepX > 0 ? 2 : 8) | (stepY > 0 ? 4 : 1);
            if (!ExecutionEdgeOpen(nextX,nextY,direction,
                    Footprint.FpLevel(collisionSize),mt,self,ignore,staticOnly))
                return true;
            cellX = nextX;
            cellY = nextY;
            tMaxX += tDeltaX;
            tMaxY += tDeltaY;
        }
        return false;
    }

    // FUN_6f115480 执行层跨格判定: 按档位(16/32/48)分发到 FUN_6f0f5ba0/5d90/
    // 60d0/6420 的前沿边格段表。方向位: 1=dy<0 2=dx>0 4=dy>0 8=dx<0。
    // H/V/块谓词 (FUN_6f0f5540/53d0/5340) 逐格用 FUN_6f0f5100 单格语义。
    // ⚠️ 待核 (对照矩阵 §5.4): 上述四个段表函数的 VA **不在 `_re_path` 证据集内**
    // (RE 只闭合了 FUN_6f0f5460 前沿弧段与四档 (offset,side))。本表内容仍为早期
    // 反汇编所得；细搜的附加格只在 Acc+0x90==2 时检查，不能沿用此表。
    // 档位入参来源 (`FpLevel(collisionSize)`) 亦无 RE 依据 —— 在补证前不得当作已对标。
    bool TraversalCellOpen(int x,int y,MovementType mt,UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore,bool staticOnly)=>staticOnly
            ?IsStaticPathable(x,y,mt,self):!IsBlocked(x,y,mt,self,ignore);

    bool HorizontalOpen(int x,int y,int count,MovementType mt,UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore,bool staticOnly)
    {
        for(int i=0;i<count;i++)
            if(!TraversalCellOpen(x+i,y,mt,self,ignore,staticOnly))return false;
        return true;
    }

    bool VerticalOpen(int x,int y,int count,MovementType mt,UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore,bool staticOnly)
    {
        for(int i=0;i<count;i++)
            if(!TraversalCellOpen(x,y+i,mt,self,ignore,staticOnly))return false;
        return true;
    }

    bool RectangleOpen(int x,int y,int width,int height,MovementType mt,UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore,bool staticOnly)
    {
        for(int row=0;row<height;row++)
            if(!HorizontalOpen(x,y+row,width,mt,self,ignore,staticOnly))return false;
        return true;
    }

    bool ExecutionEdgeOpen(int x,int y,int direction,int tier,MovementType mt,
        UnitLegacy self,IReadOnlySet<UnitLegacy> ignore,bool staticOnly)
    {
        bool O(int ox,int oy)=>TraversalCellOpen(ox,oy,mt,self,ignore,staticOnly);
        bool H(int hx,int hy,int n)=>HorizontalOpen(hx,hy,n,mt,self,ignore,staticOnly);
        bool V(int vx,int vy,int n)=>VerticalOpen(vx,vy,n,mt,self,ignore,staticOnly);
        bool All(int bx,int by,int w,int h)=>RectangleOpen(
            bx,by,w,h,mt,self,ignore,staticOnly);
        switch (tier)
        {
            case 0:
                if (!O(x,y)) return false;
                return direction switch
                {
                    3 => O(x-1,y)&&O(x,y+1),
                    6 => O(x-1,y)&&O(x,y-1),
                    9 => O(x+1,y)&&O(x,y+1),
                    12 => O(x+1,y)&&O(x,y-1),
                    _ => true,
                };
            case 1:
                switch (direction)
                {
                    case 1: return H(x - 1, y - 1, 2);
                    case 2: return V(x, y - 1, 2);
                    case 3: return H(x - 2, y - 1, 3) && V(x, y, 2);
                    case 4: return H(x - 1, y, 2);
                    case 6: return H(x - 2, y, 3) && V(x, y - 2, 2);
                    case 8: return V(x - 1, y - 1, 2);
                    case 9: return H(x - 1, y - 1, 3) && V(x, y, 2);
                    case 12: return H(x - 1, y, 3) && V(x, y - 2, 2);
                    default: return All(x - 1, y - 1, 2, 2);
                }
            case 2:
                switch (direction)
                {
                    case 1: return H(x - 1, y - 1, 3);
                    case 2: return V(x + 1, y - 1, 3);
                    case 3: return H(x - 2, y - 1, 4) && V(x + 1, y, 3);
                    case 4: return H(x - 1, y + 1, 3);
                    case 6: return H(x - 2, y + 1, 4) && V(x + 1, y - 2, 3);
                    case 8: return V(x - 1, y - 1, 3);
                    case 9: return H(x - 1, y - 1, 4) && V(x - 1, y, 3);
                    case 12: return H(x - 1, y + 1, 4) && V(x - 1, y - 2, 3);
                    default: return All(x - 1, y - 1, 3, 3);
                }
            default:
                switch (direction)
                {
                    case 1: return H(x - 2, y - 2, 4);
                    case 2: return V(x + 1, y - 2, 4);
                    case 3: return H(x - 3, y - 2, 5) && V(x + 1, y - 1, 4);
                    case 4: return H(x - 2, y + 1, 4);
                    case 6: return H(x - 3, y + 1, 5) && V(x + 1, y - 3, 4);
                    case 8: return V(x - 2, y - 2, 4);
                    case 9: return H(x - 2, y - 2, 5) && V(x - 2, y - 1, 4);
                    case 12: return H(x - 2, y + 1, 5) && V(x - 2, y - 3, 4);
                    default: return All(x - 2, y - 2, 4, 4);
                }
        }
    }

    internal bool IsStaticFootprintBlocked(int cx, int cy, MovementType mt, float collisionSize,UnitLegacy self=null)
    {
        var profile=CreateStaticFootprintProfile(collisionSize);
        return IsStaticFootprintBlocked(cx,cy,mt,profile,self);
    }

    internal readonly struct StaticFootprintProfile
    {
        public readonly int Cells;
        public readonly Vec2 Offset;
        public readonly float Half;

        public StaticFootprintProfile(int Cells, Vec2 Offset, float Half)
        {
            this.Cells = Cells;
            this.Offset = Offset;
            this.Half = Half;
        }
    }
    internal StaticFootprintProfile CreateStaticFootprintProfile(float collisionSize)
    {
        int cells=Footprint.PathingCells(collisionSize);
        return new(cells,Footprint.CenterOffset(cells),cells*CellSize*.5f);
    }

    internal bool IsStaticFootprintBlocked(int cx,int cy,MovementType mt,
        in StaticFootprintProfile profile,UnitLegacy self=null)
    {
        int cells=profile.Cells;
        int minX,minY;
        if(_exactCellGeometry&&(uint)(cx+65536)<=131072u&&(uint)(cy+65536)<=131072u)
        {minX=cx-cells/2;minY=cy-cells/2;}
        else
        {
            Vec2 offset=profile.Offset;
            float centerX = WorldX(cx) + offset.X;
            float centerY = WorldY(cy) + offset.Y;
            float half = profile.Half;
            minX=CellX(centerX-half);minY=CellY(centerY-half);
        }
        for (int y = 0; y < cells; y++)
        for (int x = 0; x < cells; x++)
            if (!IsStaticPathable(minX + x, minY + y, mt,self)) return true;
        return false;
    }

    // 动态层维护 ----------------------------------------------------------

    // FUN_6f10cce0 -> FUN_6f041c60 registers a discrete, cell-anchored
    // Presence rectangle. This is separate from the continuous mover bounds
    // used by FUN_6f10cc20. The four classes cover 1x1, 2x2, 3x3 and 4x4.
    internal (int Left, int Bottom, int Right, int Top) NativePresenceCellBounds(
        Vec2 position, float collisionSize)
    {
        var rect = ET.StandalonePathing.Execution.NativePresenceGeometry.ComputeClass(
            new ET.StandalonePathing.Core.WorldPt(
                (position.X - OriginX) / CellSize,
                (position.Y - OriginY) / CellSize),
            Footprint.FpLevel(collisionSize));
        return (rect.X0, rect.Y0, rect.X1 - 1, rect.Y1 - 1);
    }

    public void AddUnit(UnitLegacy unit)
    {
        if (unit == null || unit.Hidden) return;
        CPaWarp.Register(this, unit, NotifyConnectorChanged);
        if (_unitNodes.ContainsKey(unit)) return;
        if (ChannelOf(unit.MovementType) == MovementChannel.None) return;
        uint channel = unit.PathingPresenceMask;
        var (minCellX,minCellY,maxCellX,maxCellY) =
            NativePresenceCellBounds(unit.Pos,unit.CollisionSize);
        int validMinX=Math.Max(0,minCellX),validMinY=Math.Max(0,minCellY);
        int validMaxX=Math.Min(Width-1,maxCellX),validMaxY=Math.Min(Height-1,maxCellY);
        int cellCount=validMaxX<validMinX||validMaxY<validMinY?0:
            (validMaxX-validMinX+1)*(validMaxY-validMinY+1);
        int[] indices=System.Buffers.ArrayPool<int>.Shared.Rent(Math.Max(1,cellCount));
        int index=0;
        for(int cy=validMinY;cy<=validMaxY;cy++)
        for(int cx=validMinX;cx<=validMaxX;cx++)
        {
            int cellIdx=cy*Width+cx;
            int nodeIdx = AllocNode();
            var n = new PresenceNode
            {
                Prev = -1,
                Next = Cells[cellIdx].ChainHead,
                CellIdx = cellIdx,
                UnitLegacy = unit,
                PresenceMask = channel,
                RecordSequence = _terrain.NextPathingRecordSequence(),
                JobId = -1,
            };
            if (Cells[cellIdx].ChainHead != -1)
            {
                var head = _nodes[Cells[cellIdx].ChainHead];
                head.Prev = nodeIdx;
                _nodes[Cells[cellIdx].ChainHead] = head;
            }
            Cells[cellIdx].ChainHead = nodeIdx;
            _nodes[nodeIdx] = n;
            indices[index++] = nodeIdx;
        }
        _unitNodes[unit] = new PresenceRegistration(indices,index);
    }

    public void RemoveUnit(UnitLegacy unit)
    {
        CPaWarp.Unregister(this, unit, NotifyConnectorChanged);
        _dynamicAlongCandidates.Remove(unit);
        RemovePresence(unit);
    }

    void RemovePresence(UnitLegacy unit)
    {
        if (!_unitNodes.TryGetValue(unit,out PresenceRegistration registration))return;
        for(int index=0;index<registration.Count;index++)
            UnlinkNode(registration.Nodes[index]);
        _unitNodes.Remove(unit);
        System.Buffers.ArrayPool<int>.Shared.Return(registration.Nodes);
    }

    // 单位移动后更新 Presence 链 (旧格移除新格添加)
    public void OnUnitMoved(UnitLegacy unit)
    {
        CPaWarp.UpdateStamp(this, unit, NotifyConnectorChanged);
        // SetUnitPathing(false)、死亡、Locust dummy 和建筑都不属于动态 Presence。
        // 它们仍可能被脚本 SetUnitX/Y 或表现插值改坐标；此时只能确保摘链，不能
        // 因“当前不在字典”而重新 AddUnit，否则会留下 A* 可见、Collision 不可见的幽灵障碍。
        if (unit == null || unit.IsBuilding || unit.Removed || unit.Hidden || !unit.Alive
            || !unit.PathingEnabled || unit.SpatiallyDetached
            || ChannelOf(unit.MovementType) == MovementChannel.None)
        {
            if (unit != null) RemovePresence(unit);
            return;
        }
        if (!_unitNodes.TryGetValue(unit,out PresenceRegistration registration))
        {
            AddUnit(unit);
            return;
        }
        // Continuous movement normally stays inside the same quantized Presence
        // rectangle for several ticks.  Re-linking every covered cell (and
        // returning/renting its node-index array) cannot change any path query
        // until that rectangle crosses a cell boundary.
        if(PresenceMatchesCurrentBounds(unit,registration))return;
        UpdatePresenceBounds(unit,registration);
    }

    void UpdatePresenceBounds(UnitLegacy unit,PresenceRegistration previous)
    {
        var (minX,minY,maxX,maxY) = NativePresenceCellBounds(unit.Pos,unit.CollisionSize);
        int left=Math.Max(0,minX);
        int bottom=Math.Max(0,minY);
        int right=Math.Min(Width-1,maxX);
        int top=Math.Min(Height-1,maxY);
        int count=right<left||top<bottom?0:(right-left+1)*(top-bottom+1);
        int[] indices=System.Buffers.ArrayPool<int>.Shared.Rent(Math.Max(1,count));
        uint channel=unit.PathingPresenceMask;
        int old=0,index=0;
        // Both registrations are in cell-index order. Like 0faed0, retain
        // intersection nodes in place: re-inserting them changes 114ab0 order.
        for(int y=bottom;y<=top;y++)
        for(int x=left;x<=right;x++)
        {
            int cell=y*Width+x;
            while(old<previous.Count && _nodes[previous.Nodes[old]].CellIdx<cell)
                UnlinkNode(previous.Nodes[old++]);
            int nodeIdx;
            if(old<previous.Count && _nodes[previous.Nodes[old]].CellIdx==cell)
            {
                nodeIdx=previous.Nodes[old++];
                var retained=_nodes[nodeIdx];
                retained.PresenceMask=channel;
                _nodes[nodeIdx]=retained;
            }
            else
            {
                nodeIdx=AllocNode();
                int headIdx=Cells[cell].ChainHead;
                _nodes[nodeIdx]=new PresenceNode
                {
                    Prev=-1,Next=headIdx,CellIdx=cell,UnitLegacy=unit,PresenceMask=channel,JobId=-1,
                    RecordSequence=_terrain.NextPathingRecordSequence(),
                };
                if(headIdx!=-1)
                {
                    var head=_nodes[headIdx];head.Prev=nodeIdx;_nodes[headIdx]=head;
                }
                Cells[cell].ChainHead=nodeIdx;
            }
            indices[index++]=nodeIdx;
        }
        while(old<previous.Count)UnlinkNode(previous.Nodes[old++]);
        _unitNodes[unit]=new PresenceRegistration(indices,index);
        System.Buffers.ArrayPool<int>.Shared.Return(previous.Nodes);
    }

    bool PresenceMatchesCurrentBounds(UnitLegacy unit,PresenceRegistration registration)
    {
        uint channel=unit.PathingPresenceMask;
        var (minCellX,minCellY,maxCellX,maxCellY) =
            NativePresenceCellBounds(unit.Pos,unit.CollisionSize);
        int validMinX=Math.Max(0,minCellX),validMinY=Math.Max(0,minCellY);
        int validMaxX=Math.Min(Width-1,maxCellX),validMaxY=Math.Min(Height-1,maxCellY);
        int count=validMaxX<validMinX||validMaxY<validMinY?0:
            (validMaxX-validMinX+1)*(validMaxY-validMinY+1);
        if(count!=registration.Count)return false;
        int index=0;
        for(int cy=validMinY;cy<=validMaxY;cy++)
        for(int cx=validMinX;cx<=validMaxX;cx++)
        {
            PresenceNode node=_nodes[registration.Nodes[index++]];
            if(node.CellIdx!=cy*Width+cx||node.PresenceMask!=channel)
                return false;
        }
        return true;
    }

    public bool ContainsUnit(UnitLegacy unit) => _unitNodes.ContainsKey(unit);
    public IReadOnlyCollection<UnitLegacy> RegisteredUnits => _unitNodes.Keys;

    // Waygate 连接层转发 (实现在 CPaWarp) -------------------------------------
    public void RefreshWaygateConnector(UnitLegacy unit) => CPaWarp.Register(this, unit, NotifyConnectorChanged);
    public byte ConnectorIdAt(int cellX, int cellY) => CPaWarp.IdAt(this, cellX, cellY);
    public bool TryGetActiveConnector(byte id, out UnitLegacy gate) => CPaWarp.TryGetActive(this, id, out gate);

    // 查询单位附近 radius 范围内的其他单位 (用 Presence 链, 供分离力用)
    public List<UnitLegacy> EnumerateNearby(UnitLegacy unit, float radius)
    {
        var result = new List<UnitLegacy>();
        var seen = new HashSet<UnitLegacy>();
        CollectNearby(unit,radius,result,seen);
        return result;
    }

    // Hot-path overload for CPoSeparate. The caller owns and reuses both
    // scratch collections, avoiding one List and one HashSet per stationary
    // unit on every separation update.
    internal void CollectNearby(UnitLegacy unit,float radius,List<UnitLegacy> result,
        HashSet<UnitLegacy> seen)
    {
        result.Clear();
        seen.Clear();
        if (unit == null) return;
        int cx = CellX(unit.Pos.X), cy = CellY(unit.Pos.Y);
        int r = Math.Max(1, (int)(radius / CellSize) + 1);
        for (int dy = -r; dy <= r; dy++)
        for (int dx = -r; dx <= r; dx++)
        {
            int ncx = cx + dx, ncy = cy + dy;
            if (!InBounds(ncx, ncy)) continue;
            int node = Cells[ncy * Width + ncx].ChainHead;
            while (node != -1)
            {
                var n = _nodes[node];
                if (n.UnitLegacy != null && n.UnitLegacy != unit && n.UnitLegacy.Alive && seen.Add(n.UnitLegacy))
                    result.Add(n.UnitLegacy);
                node = n.Next;
            }
        }
    }

    int AllocNode()
    {
        if (_freeList != -1)
        {
            int idx = _freeList;
            _freeList = _nodes[idx].Next;
            return idx;
        }
        _nodes.Add(default);
        return _nodes.Count - 1;
    }

    void UnlinkNode(int idx)
    {
        var n = _nodes[idx];
        if (n.Prev != -1)
        {
            var prev = _nodes[n.Prev];
            prev.Next = n.Next;
            _nodes[n.Prev] = prev;
        }
        else
        {
            Cells[n.CellIdx].ChainHead = n.Next;   // 是链头: O(1) 更新
        }
        if (n.Next != -1)
        {
            var next = _nodes[n.Next];
            next.Prev = n.Prev;
            _nodes[n.Next] = next;
        }
        // 入空闲链
        n.Prev = -1;
        n.Next = _freeList;
        n.CellIdx = -1;
        n.UnitLegacy = null;
        _nodes[idx] = n;
        _freeList = idx;
    }

    public int JobId => _jobId;
    public void NewJob()
    {
        if(_jobId==int.MaxValue)
        {
            for(int index=0;index<Cells.Length;index++)Cells[index].QueryJob=0;
            _jobId=1;
        }
        else _jobId++;
    }
    public int NodeCount => _nodes.Count;
    public int TrackedUnitCount => _unitNodes.Count;
}
