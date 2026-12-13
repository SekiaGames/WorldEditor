using System;
using System.Collections.Generic;
using ET.OpenWC3.Game;
using ET.StandalonePathing.Core;
namespace ET.OpenWC3.Pathing;


public sealed partial class CProximityMap : CBaseMap<CPmCell>
{
    internal readonly List<PresenceNode> _nodes;     // 节点池
    readonly Dictionary<UnitLegacy, PresenceRegistration> _unitNodes;

    readonly bool _exactCellGeometry;
    readonly HashSet<UnitLegacy> _dynamicAlongCandidates =
        new(64,ReferenceEqualityComparer.Instance);
    internal ET.EntityRef<War3PathingQueryState> QueryStateRef;
    War3PathingQueryState QueryState
    {
        get
        {
            if (QueryStateRef.Entity == null && SceneRef.Entity is { } scene)
                QueryStateRef = scene.GetComponent<War3PathingQueryState>()
                    ?? scene.AddComponent<War3PathingQueryState>();
            return QueryStateRef.Entity;
        }
    }

    internal struct PresenceNode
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

    internal static uint QueryMaskOf(MovementType mt, UnitLegacy self) =>
        self?.PathingQueryMask ?? DefaultQueryMaskOf(mt);

    // 托管静态查询 (基础地形 + 建筑 PathTex overlay)
    public bool IsStaticPathable(int cx, int cy, MovementType mt,UnitLegacy self=null)
    {
        if (!InBounds(cx, cy)) return false;
        if(self?.NativePathingQueryMask is uint mask)return _terrain.IsNativePathable(cx,cy,mask);
        return _terrain.IsPathable(cx, cy, mt);
    }

    internal bool IsBasePathable(int cx,int cy,MovementType mt,UnitLegacy self)=>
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

    internal static bool UnitBlocksPathing(UnitLegacy u, UnitLegacy self) => u != null && u.Alive
        && u.PathingEnabled
        && !u.MovingPresenceFilteredForPlanning
        && !u.State.Is(StateModType.DisableUnitCollision);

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
        if(Cells[index].QueryJob==QueryState.QueryJobId)return Cells[index].QueryBlocked;
        bool blocked=IsBlockedCore(cx,cy,mt,searcher,self,ignore,selfIgnoresUnits,
            forceOccupancy);
        Cells[index].QueryJob=QueryState.QueryJobId;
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

    internal bool IsStaticAnchorFootprintBlocked(int cx, int cy,
        MovementType mt, int cells)
    {
        for (int y = 0; y < cells; y++)
        for (int x = 0; x < cells; x++)
            if (!IsStaticPathable(cx + x, cy + y, mt))
                return true;
        return false;
    }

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

    bool IsGridTraversalBlocked(float startX, float startY, float endX, float endY,
        MovementType mt, float collisionSize, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore, bool staticOnly)
    {
        int cellX = CellX(startX), cellY = CellY(startY);
        int endCellX = CellX(endX), endCellY = CellY(endY);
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
        if (QueryState.PresenceFreeList != -1)
        {
            int idx = QueryState.PresenceFreeList;
            QueryState.PresenceFreeList = _nodes[idx].Next;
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
        n.Next = QueryState.PresenceFreeList;
        n.CellIdx = -1;
        n.UnitLegacy = null;
        _nodes[idx] = n;
        QueryState.PresenceFreeList = idx;
    }

    public int JobId => QueryState.QueryJobId;
    public void NewJob()
    {
        if(QueryState.QueryJobId==int.MaxValue)
        {
            for(int index=0;index<Cells.Length;index++)Cells[index].QueryJob=0;
            QueryState.QueryJobId=1;
        }
        else QueryState.QueryJobId++;
    }
    public int NodeCount => _nodes.Count;
    public int TrackedUnitCount => _unitNodes.Count;
    internal Vec2 ResolveCreatedBuildingPlacement(UnitLegacy building,
        Func<Vec2,bool> acceptsProjectedPoint,out bool found) =>
        CProximityPlacementSystem.ResolveCreatedBuildingPlacement(this, building, acceptsProjectedPoint, out found);

    internal Vec2 ResolveAltarRevive(UnitLegacy hero, UnitLegacy altar, out bool producerFound,
        out bool correctionFound) =>
        CProximityPlacementSystem.ResolveAltarRevive(this, hero, altar, out producerFound, out correctionFound);

    internal Vec2 ResolveStoredWorkerExit(UnitLegacy worker, out bool producerFound,
        out bool correctionFound) =>
        CProximityPlacementSystem.ResolveStoredWorkerExit(this, worker, out producerFound, out correctionFound);

    internal Vec2 ResolveHumanConstructionPosition(UnitLegacy worker, out bool found) =>
        CProximityPlacementSystem.ResolveHumanConstructionPosition(this, worker, out found);

    public bool TryResolveSpawnPlacement(UnitLegacy unit, Vec2 desired, out Vec2 position) =>
        CProximityPlacementSystem.TryResolveSpawnPlacement(this, unit, desired, out position);

    public bool TryResolveProducedUnitPlacement(UnitLegacy unit,UnitLegacy producer,out Vec2 position) =>
        CProximityPlacementSystem.TryResolveProducedUnitPlacement(this, unit, producer, out position);

    internal bool HarvestTargetRecordInRing(int cx,int cy,int ring,int span,
        CPathingFootprint footprint,UnitLegacy target,int overlayHandle=0) =>
        CProximityPresenceProbeSystem.HarvestTargetRecordInRing(this, cx, cy, ring, span, footprint, target, overlayHandle);

    internal bool TryProbeNativePresenceCell(int cx, int cy, MovementType movement,
        UnitLegacy self, UnitLegacy focus, bool inclusive, out NativeCellQueryResult result) =>
        CProximityPresenceProbeSystem.TryProbeNativePresenceCell(this, cx, cy, movement, self, focus, inclusive, out result);

    internal bool TryProbeNativePathTexCell(int cx, int cy, MovementType movement,
        UnitLegacy self, int focusOverlayHandle, out NativeCellQueryResult result) =>
        CProximityPresenceProbeSystem.TryProbeNativePathTexCell(this, cx, cy, movement, self, focusOverlayHandle, out result);

    internal bool TryProbeNativePathTexCell(int cx, int cy, MovementType movement,
        UnitLegacy self, int focusOverlayHandle, UnitLegacy focusUnit,
        out NativeCellQueryResult result, bool inclusive = false, bool targetIdentityOnly = false) =>
        CProximityPresenceProbeSystem.TryProbeNativePathTexCell(this, cx, cy, movement, self,
            focusOverlayHandle, focusUnit, out result, inclusive, targetIdentityOnly);

    public bool LocalCollisionEnabled { get; set; } =
        Environment.GetEnvironmentVariable("OPENWC3_LOCAL_COLLISION") != "0";
    public long LocalCollisionBlockedCount { get; internal set; }
    internal readonly Stack<List<UnitLegacy>> _localCollisionLists = new();

    internal List<UnitLegacy> RentLocalCollisionList() =>
        CProximityLocalCollisionSystem.RentLocalCollisionList(this);

    internal void ReturnLocalCollisionList(List<UnitLegacy> result) =>
        CProximityLocalCollisionSystem.ReturnLocalCollisionList(this, result);

    internal void CollectLocalCollision(UnitLegacy self, Vec2 from, Vec2 toward,
        List<UnitLegacy> result) =>
        CProximityLocalCollisionSystem.CollectLocalCollision(this, self, from, toward, result);

    internal void CollectLocalCollisionCells(UnitLegacy self, int x, int y,
        int direction, List<UnitLegacy> result) =>
        CProximityLocalCollisionSystem.CollectLocalCollisionCells(this, self, x, y, direction, result);

}
