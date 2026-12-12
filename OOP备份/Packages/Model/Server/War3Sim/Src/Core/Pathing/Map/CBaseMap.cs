using System;
namespace ET.OpenWC3.Pathing;

[Flags]
public enum MovementChannel : byte
{
    None = 0,
    Ground = 1,
    Air = 2,
    Sea = 4,
}

public struct CPmCell
{
    // 原生 entry 低 24 位: Presence 双向链链头节点索引, -1 = 空
    public int ChainHead;
    public byte ConnectorId;
    // 前沿查询缓存: 本格最近被哪个 job 求值过
    public int QueryJob;
    public bool QueryBlocked;
}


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
