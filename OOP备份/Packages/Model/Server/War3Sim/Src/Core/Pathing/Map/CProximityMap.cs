using System;
using System.Collections.Generic;
using ET.OpenWC3.Game;
using ET.StandalonePathing.Core;
namespace ET.OpenWC3.Pathing;


public sealed partial class CProximityMap : CBaseMap<CPmCell>
{
    internal readonly List<PresenceNode> _nodes;     // 节点池
    internal readonly Dictionary<UnitLegacy, PresenceRegistration> _unitNodes;

    internal readonly bool _exactCellGeometry;
    internal readonly HashSet<UnitLegacy> _dynamicAlongCandidates =
        new(64,ReferenceEqualityComparer.Instance);
    internal ET.EntityRef<War3PathingQueryState> QueryStateRef;
    internal War3PathingQueryState QueryState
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

    internal readonly struct PresenceRegistration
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
        UnitLegacy self, IReadOnlySet<UnitLegacy> ignore, IReadOnlySet<UnitLegacy> forceOccupancy = null) =>
        CProximityRingQuerySystem.BlockMaskRing(this, cx, cy, ring, span, mt, self, ignore, forceOccupancy);

    internal uint BlockMaskRing(int cx, int cy, int ring, int span, MovementType mt,
        UnitLegacy self, IReadOnlySet<UnitLegacy> ignore, IReadOnlySet<UnitLegacy> forceOccupancy,
        byte[] memo, int[] memoStamps, int stamp) =>
        CProximityRingQuerySystem.BlockMaskRing(this, cx, cy, ring, span, mt, self, ignore, forceOccupancy, memo, memoStamps, stamp);

    internal bool ContactRecordInRing(int cx, int cy, int ring, int span,
        MovementType mt, UnitLegacy target, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore,
        IReadOnlySet<UnitLegacy> forceOccupancy) =>
        CProximityRingQuerySystem.ContactRecordInRing(this, cx, cy, ring, span, mt, target, self, ignore, forceOccupancy);

    internal bool PathTexRecordInRing(int cx,int cy,int ring,int span,
        MovementType mt,CPathingFootprint target,UnitLegacy self) =>
        CProximityRingQuerySystem.PathTexRecordInRing(this, cx, cy, ring, span, mt, target, self);

    internal bool TryDescribeCell(int cx, int cy, MovementType mt, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore, out bool coreBlocked, out string occupants) =>
        CProximityRingQuerySystem.TryDescribeCell(this, cx, cy, mt, self, ignore, out coreBlocked, out occupants);

    internal void DescribeCellBlockers(int cx, int cy, MovementType mt, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore, List<UnitLegacy> owners, out bool staticBlocked) =>
        CProximityRingQuerySystem.DescribeCellBlockers(this, cx, cy, mt, self, ignore, owners, out staticBlocked);

    internal IReadOnlyList<UnitLegacy> BlockingUnitsInRing(int cx, int cy, int ring, int span,
        MovementType mt, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore,
        IReadOnlySet<UnitLegacy> forceOccupancy) =>
        CProximityRingQuerySystem.BlockingUnitsInRing(this, cx, cy, ring, span, mt, self, ignore, forceOccupancy);

    // 只检查动态 Presence，供已由静态分层金字塔判定可走性的边界节点使用。
    // 静态阻挡格不能通过 IsBlocked 的合并结果反推 Presence，因此先跳过它们。
    internal bool IsDynamicFootprintBlocked(int cx, int cy, MovementType mt,
        float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore = null) =>
        CProximityFootprintSystem.IsDynamicFootprintBlocked(this, cx, cy, mt, collisionSize, self, ignore);


    internal bool IsStaticAnchorFootprintBlocked(int cx, int cy,
        MovementType mt, int cells) =>
        CProximityFootprintSystem.IsStaticAnchorFootprintBlocked(this, cx, cy, mt, cells);


    public bool FootprintTouchesUnit(int cx, int cy, float collisionSize, UnitLegacy target) =>
        CProximityFootprintSystem.FootprintTouchesUnit(this, cx, cy, collisionSize, target);


    public bool IsBlockedAlong(float startX, float startY, float endX, float endY,
        MovementType mt, float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore = null) =>
        CProximityTraversalSystem.IsBlockedAlong(this, startX, startY, endX, endY, mt, collisionSize, self, ignore);

    internal bool IsDynamicBlockedAlongExact(Vec2 start, Vec2 end, MovementType mt,
        float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore,
        bool stationaryOnly = false) =>
        CProximityTraversalSystem.IsDynamicBlockedAlongExact(this, start, end, mt, collisionSize, self, ignore, stationaryOnly);

    public bool IsStaticBlockedAlong(Vec2 start, Vec2 end, MovementType mt,
        float collisionSize) =>
        CProximityTraversalSystem.IsStaticBlockedAlong(this, start, end, mt, collisionSize);

    internal bool IsNativeStaticRopeBlockedAlong(Vec2 start, Vec2 end,
        MovementType mt, float collisionSize) =>
        CProximityTraversalSystem.IsNativeStaticRopeBlockedAlong(this, start, end, mt, collisionSize);

    internal bool IsNativeRopeBlockedAlong(Vec2 start, Vec2 end,
        MovementType mt, float collisionSize, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore, bool staticOnly = false) =>
        CProximityTraversalSystem.IsNativeRopeBlockedAlong(this, start, end, mt, collisionSize, self, ignore, staticOnly);

    internal bool IsStaticFootprintBlocked(int cx, int cy, MovementType mt, float collisionSize,UnitLegacy self=null) =>
        CProximityFootprintSystem.IsStaticFootprintBlocked(this, cx, cy, mt, collisionSize, self);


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
    internal StaticFootprintProfile CreateStaticFootprintProfile(float collisionSize) =>
        CProximityFootprintSystem.CreateStaticFootprintProfile(this, collisionSize);


    internal bool IsStaticFootprintBlocked(int cx,int cy,MovementType mt,
        in StaticFootprintProfile profile,UnitLegacy self=null) =>
        CProximityFootprintSystem.IsStaticFootprintBlocked(this, cx, cy, mt, in profile, self);


    // 动态层维护 ----------------------------------------------------------

    internal (int Left, int Bottom, int Right, int Top) NativePresenceCellBounds(
        Vec2 position, float collisionSize) =>
        CProximityPresenceRegistrationSystem.NativePresenceCellBounds(this, position, collisionSize);

    public void AddUnit(UnitLegacy unit) => CProximityPresenceRegistrationSystem.AddUnit(this, unit);
    public void RemoveUnit(UnitLegacy unit) => CProximityPresenceRegistrationSystem.RemoveUnit(this, unit);
    public void OnUnitMoved(UnitLegacy unit) => CProximityPresenceRegistrationSystem.OnUnitMoved(this, unit);
    public bool ContainsUnit(UnitLegacy unit) => CProximityPresenceRegistrationSystem.ContainsUnit(this, unit);
    public IReadOnlyCollection<UnitLegacy> RegisteredUnits =>
        CProximityPresenceRegistrationSystem.RegisteredUnits(this);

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

    internal int AllocNode() => CProximityPresenceRegistrationSystem.AllocNode(this);
    internal void UnlinkNode(int idx) => CProximityPresenceRegistrationSystem.UnlinkNode(this, idx);
    public int JobId => CProximityPresenceRegistrationSystem.JobId(this);
    public void NewJob() => CProximityPresenceRegistrationSystem.NewJob(this);
    public int NodeCount => CProximityPresenceRegistrationSystem.NodeCount(this);
    public int TrackedUnitCount => CProximityPresenceRegistrationSystem.TrackedUnitCount(this);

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
