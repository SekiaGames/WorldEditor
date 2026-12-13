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
    public bool IsStaticPathable(int cx, int cy, MovementType mt,UnitLegacy self=null) =>
        CProximityQuerySystem.IsStaticPathable(this, cx, cy, mt, self);
    internal bool IsBasePathable(int cx,int cy,MovementType mt,UnitLegacy self) =>
        CProximityQuerySystem.IsBasePathable(this, cx, cy, mt, self);
    internal object TraceCell(int cx, int cy, MovementType mt, UnitLegacy requester) =>
        CProximityQuerySystem.TraceCell(this, cx, cy, mt, requester);
    public bool IsBlocked(int cx, int cy, MovementType mt, UnitLegacy self,
        IReadOnlySet<UnitLegacy> ignore = null, IReadOnlySet<UnitLegacy> forceOccupancy = null) =>
        CProximityQuerySystem.IsBlocked(this, cx, cy, mt, self, ignore, forceOccupancy);

    internal static bool UnitBlocksPathing(UnitLegacy u, UnitLegacy self) => u != null && u.Alive
        && u.PathingEnabled
        && !u.MovingPresenceFilteredForPlanning
        && !u.State.Is(StateModType.DisableUnitCollision);

    public bool IsFootprintBlockedInclusive(Vec2 position, MovementType mt,
        float collisionSize, UnitLegacy self, Func<UnitLegacy, bool> ignoreUnit = null) =>
        CProximityQuerySystem.IsFootprintBlockedInclusive(this, position, mt, collisionSize, self, ignoreUnit);
    public Vec2 FindNearestLegalPointInclusive(UnitLegacy self, Vec2 desired, int maxRings,
        Func<Vec2, bool> extraCheck = null, Func<UnitLegacy, bool> ignoreUnit = null) =>
        CProximityQuerySystem.FindNearestLegalPointInclusive(this, self, desired, maxRings, extraCheck, ignoreUnit);
    public bool TryFindNearestLegalPointInclusive(UnitLegacy self, Vec2 desired, int maxRings,
        out Vec2 resolved, Func<Vec2, bool> extraCheck = null,
        Func<UnitLegacy, bool> ignoreUnit = null) =>
        CProximityQuerySystem.TryFindNearestLegalPointInclusive(this, self, desired, maxRings, out resolved, extraCheck, ignoreUnit);
    public bool IsFootprintBlocked(int cx, int cy, MovementType mt, float collisionSize, UnitLegacy self, IReadOnlySet<UnitLegacy> ignore = null) =>
        CProximityQuerySystem.IsFootprintBlocked(this, cx, cy, mt, collisionSize, self, ignore);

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
