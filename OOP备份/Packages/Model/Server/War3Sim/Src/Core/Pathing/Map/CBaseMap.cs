using System;
namespace ET.OpenWC3.Pathing;

// 移动通道 (对标原生 moveMask 位交集判断): 同通道单位互相阻挡, 跨通道不挡。
// FOOT/HORSE/HOVER=Ground, FLY=Air, FLOAT=Sea, AMPHIBIOUS=Ground|Sea, 其余=None。
[Flags]
public enum MovementChannel : byte
{
    None = 0,
    Ground = 1,
    Air = 2,
    Sea = 4,
}

// NIpse::CPmCell —— 一格寻路格的动态载荷。
// 类名有 RTTI 背书, 字段布局无 (provisional); 归并口径由三个消费点决定:
// Presence 链头 / Waygate 编号 / A* 前沿查询缓存。
public struct CPmCell
{
    // 原生 entry 低 24 位: Presence 双向链链头节点索引, -1 = 空
    public int ChainHead;
    // Game.dll path cell +6: 0 = 普通格, 1..255 = Waygate id (FUN_6f031180 盖印)
    public byte ConnectorId;
    // 前沿查询缓存: 本格最近被哪个 job 求值过
    public int QueryJob;
    public bool QueryBlocked;
}

// NIpse::CBaseMap<T> (vtable 0x6f96009c, 基类 CPresenceTagged) —— 格网基类。
// 派生关系取自 RTTI: CProximityMap : CBaseMap<CPmCell> / CAcceleratorMap : CBaseMap<CPaCell>。
// 只承载"几何 + 格寻址 + 格数组", 与原生格子系统的分工一致 (CPmRegion 是它的兄弟类, 不在此链上)。

[EnableClass]
public abstract class CBaseMap<TCell> where TCell : struct
{
    protected readonly TerrainGrid _terrain;
    public readonly TCell[] Cells;
    public int Width { get; }
    public int Height { get; }

    protected CBaseMap(TerrainGrid terrain)
    {
        _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
        Width = terrain.Width;
        Height = terrain.Height;
        Cells = new TCell[Width * Height];
    }

    public TerrainGrid Terrain => _terrain;
    public int CellSize => _terrain.CellSize;
    public float OriginX => _terrain.OriginX;
    public float OriginY => _terrain.OriginY;

    public int CellX(float x) => _terrain.CellX(x);
    public int CellY(float y) => _terrain.CellY(y);
    public float WorldX(int cx) => _terrain.WorldX(cx);
    public float WorldY(int cy) => _terrain.WorldY(cy);

    public bool InBounds(int cx, int cy)
        => (uint)cx < (uint)Width && (uint)cy < (uint)Height;
    public int IndexOf(int cx, int cy) => cy * Width + cx;
}
