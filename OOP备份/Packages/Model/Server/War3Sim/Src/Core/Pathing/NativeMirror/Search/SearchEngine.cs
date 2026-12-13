using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.StandalonePathing.Search;

using Core;

// 0x24 搜索记录 —— FA-F6 + EP-F（6f110770 asm 定案字段）
public struct SearchRecord
{
    public SearchRecord() { }
    public int VisitCount;      // +0x8（堆惰性失效计数）
    public int State = -1;      // +0xc（-1=未入堆 / -2=在堆中 / 1=已弹出闭合——6f10ee80 覆写为扩展链前驱 id）
    public int Link10 = -1;
    public int G;
    public int H;
    public int Parent = -1;
    public byte Flag23;
    public byte ConnIndex20;
    public byte Tier22;
    public int X, Y;            // 格坐标（格记录 = y*宽+x 反推；块记录 = 6f110640 装入的查询代表格）
}


public struct NodeHeap
{
    public NodeHeap() { }
    // EP-X3：1-based 二叉堆，逐字节对位 6f0f4b50（push）/6f0f49a0（pop）。
    // 目 = {f, id, visit} 12B，槽 0 保留；比较只看 f。
    // push 上溯：new > parent 即停 —— **同键继续上溯**（新者更靠近根）；
    // pop 下溯：右子 f ≤ 左子 f → 取右子（**同键取右**）；last ≤ 子 → 停（同键留上）。
    private readonly List<(int key, int id, int visit)> _items = new() { (0, 0, 0) };
    public int Count => _items.Count - 1;

    public void Push(int key, int id, int visit)
    {
        _items.Add((key, id, visit));
        int i = _items.Count - 1;
        while (i > 1)
        {
            int p = i >> 1;
            if (key > _items[p].key) break;
            _items[i] = _items[p];
            i = p;
        }
        _items[i] = (key, id, visit);
    }

    public (int id, int visit) Pop()
    {
        var top = _items[1];
        int lastIdx = _items.Count - 1;
        var (lkey, lid, lvisit) = _items[lastIdx];
        _items.RemoveAt(lastIdx);
        int count = _items.Count - 1;             // 1-based 有效槽位数
        if (count >= 1)
        {
            int i = 1;
            while (true)
            {
                int c = i << 1;
                if (c > count) break;
                if (c < count && _items[c + 1].key <= _items[c].key) c++;
                if (lkey <= _items[c].key) break;
                _items[i] = _items[c];
                i = c;
            }
            _items[i] = (lkey, lid, lvisit);
        }
        return (top.id, top.visit);
    }
}

// 搜索引擎 —— FA-F1/F2/F3 + EP-F 定案度量（细搜侧；粗搜同构体 = FA-U-F4）
[EnableClass]

public sealed class SearchEngine
{
    public Pyramid Pyramid;
    public SearchRecord[] Records;
    public int CellStart = -1;
    public int CellGoal = -1;            // [this+200]（目标记录 id，同上；主循环目标测试）
    public int GoalX, GoalY;
    public int ExpandBudget = 400;



    public int Expanded;
    public int ReconstructedConnectorCount { get; internal set; }
    public int Generation;
    public int BestD2 = int.MaxValue;
    public int BestCell = -1;
    public int ChainTail94 = -3;
    public const int ChainSentinel = -3;
    public bool Coarse;                  // FA-G1：粗搜度量（15·octile / 直 15 斜 21），默认细搜（24·欧氏）
    public bool NativeFineMode;
    public Placement.PlacementQuery ArcQuery;  // FA-G1：粗搜弧段掩码脚印门控
    public int ArcClass;                       // 尺寸档（决定弧参数与掩码表）
    public bool CoarseEarlyStop;

    public NodeHeap _open = new();
    internal int _lastExpanded = -3;
    public int Pushes;
    public Action<string> DiagnosticAllocTrace;
    internal readonly Core.PyramidCtx _ctx = new();   // 惰性初始化域（每引擎一份，native Acc 自有）
    [StaticField]
    private static int _engineSeq;
    internal readonly int _engineId = ++_engineSeq;   // 版本戳混入引擎序号（共享金字塔防跨引擎碰撞）

    private readonly List<(int flag, int x, int y)> _connections = new();
    public List<(int flag, int x, int y)> Connections
        => NativeFineMode ? Pyramid.NativeConnections : _connections;
    private readonly Dictionary<int, byte> _connCells = new();
    public void SetConnection(int index, int flag, int x, int y)
    {
        while (Connections.Count <= index) Connections.Add(default);
        Connections[index] = (flag, x, y);
    }
    public void BindConnectionCell(int cellX, int cellY, int index)
    {
        if (NativeFineMode)
        {
            var l0 = Pyramid.Levels[0];
            if ((uint)cellX >= (uint)l0.Width || (uint)cellY >= (uint)l0.Height) return;
            Pyramid.StampConnectionEntries(cellX, cellY, cellX + 1, cellY + 1, (byte)index);
        }
        else
        {
            if (!Pyramid.InBase(cellX, cellY)) return;
            Pyramid.SetConnectionMarker(cellX, cellY, (byte)index);
        }
        int cellId = cellY * Width + cellX;
        if (index == 0) _connCells.Remove(cellId);
        else _connCells[cellId] = (byte)index;
    }
    // A pooled local distance query sees the same pathing-system connector table
    // as the member's fine search. Copy both edge entries and host-cell bindings.
    public void CopyConnectionsFrom(SearchEngine? source)
    {
        if (ReferenceEquals(source, this)) return;
        if (!NativeFineMode) Connections.Clear(); // native descriptors belong to the shared Pyramid
        _connCells.Clear();
        if (source == null) return;
        if (!NativeFineMode) Connections.AddRange(source.Connections);
        foreach (var pair in source._connCells) _connCells.Add(pair.Key, pair.Value);
    }
    internal byte ConnIndexOf(int id) => _connCells.TryGetValue(id, out var v) ? v : (byte)0;

    public int Width => NativeFineMode ? Pyramid.Levels[0].Width : Pyramid.BaseWidth;

    public int Scale90 = 1;
    public int ChannelShift = 0;
    public int ConnGateD8 = 1;
    public int CellRecordCount => NativeFineMode ? 0 : Width * Pyramid.BaseHeight;

    public uint QueryMask = 0x0F000001u;

    public int Begin(CellPos from, CellPos to, int sizeClassMask, int timestamp) =>
        SearchMainLoopSystem.Begin(this, from, to, sizeClassMask, timestamp);

    public int Pump() => SearchMainLoopSystem.Pump(this);

    private void UnbindFromChain(int id) => SearchRelaxSystem.UnbindFromChain(this, id);

    internal int Ed40(int tier, int x, int y)
    {
        if (NativeFineMode)
            return Pyramid.ResolveNativeTier(tier, x, y, out _, _ctx, ChannelShift);
        if (tier == 0)
        {
            if (BaseCellBlocked(x, y)) return -1;
            return Pyramid.ClimbCoarsest(x, y, y * Width + x, _ctx, ChannelShift);   // 爬层坍缩；部分挡祖先断 → 留在格记录
        }
        return Pyramid.ResolveCell(tier - 1, x, y, out _, _ctx, ChannelShift);
    }

    internal int AllocBlockRecord(int id16, int tier, int x, int y, int connByte)
    {
        int id = _ctx.BlockBase + id16;
        DiagnosticAllocTrace?.Invoke($"id={id} tier={tier} x={x} y={y}");
        if (Records.Length <= id) Array.Resize(ref Records, id + 1);
        if (Records.Length <= id) Array.Resize(ref Records, id + 1);
        ref SearchRecord r = ref Records[id];
        r.X = x; r.Y = y;
        r.Tier22 = (byte)tier;
        r.VisitCount = 0; r.State = -1; r.Link10 = -1; r.G = 0; r.H = 0; r.Parent = -1; r.Flag23 = 0;
        r.ConnIndex20 = ConnGateD8 != 0 ? (byte)connByte : (byte)0;
        return 0;
    }

    internal bool cornerGateTR(int x, int y) => CellFree(x + 1, y);
    internal bool cornerGateBR(int x, int y) => Leaf10fac0(x, y);
    internal bool cornerGateBL(int x, int y) => Leaf1118f0(x, y);

    internal bool CellFree(int x, int y) => SearchCellGateSystem.CellFree(this, x, y);
    private bool Leaf420(int x, int y) => SearchCellGateSystem.Leaf420(this, x, y);
    private bool Leaf1118f0(int x, int y) => SearchCellGateSystem.Leaf1118f0(this, x, y);
    private bool Leaf10f2d0(int x, int y) => SearchCellGateSystem.Leaf10f2d0(this, x, y);
    private bool Leaf10fac0(int x, int y) => SearchCellGateSystem.Leaf10fac0(this, x, y);
    private bool Leaf520(int x, int y) => SearchCellGateSystem.Leaf520(this, x, y);
    private bool Leaf111bc0(int x, int y) => SearchCellGateSystem.Leaf111bc0(this, x, y);
    private bool Leaf10fd00(int x, int y) => SearchCellGateSystem.Leaf10fd00(this, x, y);
    private bool Leaf1115a0(int x, int y) => SearchCellGateSystem.Leaf1115a0(this, x, y);

    private void ExpandBlock(int idx, int tier, int x, int y) =>
        SearchExpandSystem.ExpandBlock(this, idx, tier, x, y);
    internal bool _flagScratch;   // DAT_6fbc5fe0：递归层 out7 写入槽（native 全局单槽）

    internal void TryEnterRecord(int parentId, int childId, int? connectionCost = null) =>
        SearchRelaxSystem.TryEnterRecord(this, parentId, childId, connectionCost);

    private void Expand(int id) => SearchMainLoopSystem.Expand(this, id);

    // ── tier0 正交/对角探针（ed40(0) + mode-2 走廊门 + 770；-1 = 不可走）──────────────
    private bool Probe0N(int idx, int nx, int ny) => SearchRelaxSystem.Probe0N(this, idx, nx, ny);
    private bool Probe0E(int idx, int nx, int ny) => SearchRelaxSystem.Probe0E(this, idx, nx, ny);
    private bool Probe0S(int idx, int nx, int ny) => SearchRelaxSystem.Probe0S(this, idx, nx, ny);
    private bool Probe0W(int idx, int nx, int ny) => SearchRelaxSystem.Probe0W(this, idx, nx, ny);
    private bool Probe0Diag(int idx, int nx, int ny, Func<int, int, bool>? gate) =>
        SearchRelaxSystem.Probe0Diag(this, idx, nx, ny, gate);

    internal void ConnTailHook(int id, int x, int y)
    {
        var node = Records[id];
        if (node.ConnIndex20 == 0 || node.ConnIndex20 >= Connections.Count) return;
        var cn = Connections[node.ConnIndex20];
        if ((cn.flag & 1) == 0 || (cn.x == x && cn.y == y)) return;
        if (NativeFineMode)
        {
            int destination = Ed40(0, cn.x, cn.y);
            if (destination >= 0) TryEnterRecord(id, destination, 1);
            return;
        }
        if (!Passable(cn.x, cn.y)) return;
        TryEnter(id, cn.x, cn.y, 1);           // 6f111970：跳连边 cost = 源.g + 1
    }

    internal int Step(int dx, int dy)
    {
        if (!Coarse) return NativeConstants.StepCost(dx, dy);
        return (dx != 0 && dy != 0) ? 21 : 15;    // FA-G1：粗搜直 15 / 斜 21
    }

    internal bool Passable(int x, int y)
    {
        return !BaseCellBlocked(x, y);
    }                                                                      // 由 tier 块级扩展消费

    internal bool BaseCellBlocked(int x, int y)
    {
        if (Coarse) return NativeCellQuery.Probe(Pyramid, x, y, QueryMask).Blocked;
        // The 1:1 fixture uses this engine without the native fine-tier domain.
        if (!Pyramid.InBase(x, y)) return true;
        if ((Pyramid.GetBaseCell(x, y) & QueryMask & 0xff000000u) != 0) return true;
        return false;
    }

    private void TryEnter(int parentId, int x, int y, int? stepCost = null) =>
        SearchMainLoopSystem.TryEnter(this, parentId, x, y, stepCost);

    // 回溯路径（引擎无显式路数组；6f10f180 安装语义的对应物；块记录 = 代表格坐标）
    public List<CellPos> BuildPath(int goalId)
    {
        var path = new List<CellPos>();
        for (int id = goalId; id >= 0 && id != CellStart; id = Records[id].Parent)
        {
            path.Add(new CellPos(Records[id].X, Records[id].Y));
            if (Records[id].Parent < 0) break;
        }
        path.Reverse();
        return path;
    }

    public List<WorldPt> BuildNativeCoarseSlots(int nodeId, WorldPt start, WorldPt target)
    {
        var slots = new List<WorldPt>();
        for (int id = nodeId, n = 0; id >= 0 && n < Records.Length; id = Records[id].Parent, n++)
        {
            var rec = Records[id];
            slots.Add(new WorldPt(rec.X + 0.5f, rec.Y + 0.5f));
        }
        if (slots.Count == 0) return slots;
        slots[^1] = start;
        if (slots[0].FloorCell() == target.FloorCell()) slots[0] = target;
        return slots;
    }

    public List<WorldPt> BuildNativeFineSlots(int goalId, WorldPt start, WorldPt target)
    {
        var slots = new List<WorldPt>();
        float offset = Scale90 == 2 ? 1.25f : 0.75f; // 10f180: 0.25 + (Scale90==2 ? 1 : 0.5)
        for (int id = goalId, n = 0; id >= 0 && n < Records.Length; id = Records[id].Parent, n++)
        {
            var rec = Records[id];
            int x = rec.X, y = rec.Y;
            if (Scale90 == 2 && rec.Tier22 != 0)
            {
                int shift = rec.Tier22 & 31;
                int mask = (1 << shift) - 1;
                int xUpper = (x & ~mask) + mask, yUpper = (y & ~mask) + mask;
                if (x == xUpper) x--;
                if (y == yUpper) y--;
            }
            slots.Add(new WorldPt(x + offset, y + offset));
            if (rec.Flag23 != 0)
            {
                slots.Add(new WorldPt(0f, rec.Flag23));
                ReconstructedConnectorCount++;
            }
        }
        if (slots.Count > 0) { slots[0] = target; slots[^1] = start; }
        return slots;
    }
}
