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
    public int ReconstructedConnectorCount { get; private set; }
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
    private int _lastExpanded = -3;
    public int Pushes;
    public Action<string> DiagnosticAllocTrace;
    private readonly Core.PyramidCtx _ctx = new();   // 惰性初始化域（每引擎一份，native Acc 自有）
    [StaticField]
    private static int _engineSeq;
    private readonly int _engineId = ++_engineSeq;   // 版本戳混入引擎序号（共享金字塔防跨引擎碰撞）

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
    private byte ConnIndexOf(int id) => _connCells.TryGetValue(id, out var v) ? v : (byte)0;

    public int Width => NativeFineMode ? Pyramid.Levels[0].Width : Pyramid.BaseWidth;

    public int Scale90 = 1;
    public int ChannelShift = 0;
    public int ConnGateD8 = 1;
    public int CellRecordCount => NativeFineMode ? 0 : Width * Pyramid.BaseHeight;

    public uint QueryMask = 0x0F000001u;

    public int Begin(CellPos from, CellPos to, int sizeClassMask, int timestamp)
    {
        _open = new NodeHeap();
        Expanded = 0;
        ReconstructedConnectorCount = 0;
        BestD2 = int.MaxValue;
        BestCell = -1;
        _lastExpanded = -3;
        ChainTail94 = ChainSentinel;
        CoarseEarlyStop = false;
        if (Coarse && ArcQuery != null) ArcQuery.HitSelf = false;
        Generation++;
        _ctx.Stamp2c = unchecked((int)(Generation * 0x9E3779B1L + _engineId));   // 唯一（引擎, 代数）对
        _ctx.IdSource6c = 0;              // 块分配计数器（entry id16 = 低16位）
        _ctx.BlockBase = CellRecordCount; // 块记录索引 = 格记录数 + id16
        _ctx.BlockRecordAlloc = AllocBlockRecord;
        if (NativeFineMode) Records = Array.Empty<SearchRecord>();
        // 6f110980→6f0f4e50 的对应物：每次搜索前复位记录表（否则上一搜的 State/G 残留会挡路）
        for (int resetIndex = 0; resetIndex < Records.Length; resetIndex++)
        {
            ref SearchRecord r0 = ref Records[resetIndex];
            r0.State = -1; r0.G = 0; r0.Parent = -1; r0.H = 0; r0.Flag23 = 0;
        }
        int height = NativeFineMode ? Pyramid.Levels[0].Height : Pyramid.BaseHeight;
        if ((uint)from.X >= (uint)Width || (uint)from.Y >= (uint)height) return 0;
        if (Coarse)
        {
            CellStart = from.Y * Width + from.X;   // 粗搜：格 id（FA-G1 度量域）
            CellGoal = to.Y * Width + to.X;
        }
        else
        {
            CellStart = Ed40(0, from.X, from.Y);
            if (CellStart == -1) { CellGoal = -1; return 1; }  // 起格不可走：[+200]=-1 返 1（平凡）
            CellGoal = Ed40(0, to.X, to.Y);
        }
        GoalX = to.X; GoalY = to.Y;
        // 6f111380 装配序：partial 兜底初值 = 起点记录及其到目标 d²（一步未走仍交付起点）
        int bdx = from.X - to.X, bdy = from.Y - to.Y;
        BestCell = CellStart;
        BestD2 = bdx * bdx + bdy * bdy;
        if (CellStart == CellGoal) return 1;

        ref SearchRecord rec = ref Records[CellStart];
        rec.X = from.X; rec.Y = from.Y;
        if (CellStart < CellRecordCount) rec.ConnIndex20 = ConnIndexOf(CellStart);
        rec.VisitCount++;
        rec.State = -2;
        rec.Link10 = -1;
        rec.H = timestamp;                        // 暂存（源无 h）
        Pushes++; _open.Push(0, CellStart, rec.VisitCount);
        return 2;
    }

    public int Pump()
    {
        while (_open.Count > 0)
        {
            Expanded++;
            if (Expanded > ExpandBudget) return -1;       // 耗尽时计数 = 701/401（多一次增量，第 701 次未展开）
            var (id, visit) = _open.Pop();
            ref SearchRecord rec = ref Records[id];
            if (rec.VisitCount != visit) continue;    // 惰性失效跳过
            rec.State = -1; rec.Link10 = -1; rec.VisitCount++;   // native 瞬态（6f1106a0）
            if (id == CellGoal) return id;
            if (rec.Tier22 != 0) ExpandBlock(id, rec.Tier22, rec.X, rec.Y);
            else Expand(id);
            // 6f0f6c20@6f0f6c80：粗搜先展开，再读早停旗；命中时清旗，
            // 返回当前节点并跳过已触链表尾插。
            if (Coarse && CoarseEarlyStop)
            {
                CoarseEarlyStop = false;
                if (ArcQuery != null) ArcQuery.HitSelf = false;
                return id;
            }
            rec.State = ChainTail94;
            rec.Link10 = -1;
            if (ChainTail94 != ChainSentinel) Records[ChainTail94].Link10 = id;
            ChainTail94 = id;
        }
        return -1;
    }

    private void UnbindFromChain(int id)
    {
        ref SearchRecord rec = ref Records[id];
        int next = rec.Link10;
        int prev = rec.State;                     // [+0xc] = prev
        rec.VisitCount++;
        rec.State = -1;
        rec.Link10 = -1;
        if (next == -1) ChainTail94 = prev;       // 尾被解绑 → 链尾前移
        else Records[next].State = prev;          // next.prev = prev
        if (prev != ChainSentinel) Records[prev].Link10 = next;   // prev.next = next（头哨兵跳过）
    }

    private int Ed40(int tier, int x, int y)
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

    private int AllocBlockRecord(int id16, int tier, int x, int y, int connByte)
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

    private void ExpandBlock(int idx, int tier, int x, int y)
    {
        int size = 1 << tier;
        int x0 = (x >> tier) << tier, y0 = (y >> tier) << tier;
        if (Scale90 == 2)
        {
            if (x0 + size - 2 < x) x = x0 + size - 2;
            if (y0 + size - 2 < y) y = y0 + size - 2;
        }
        bool e1a = false, e1b = false, e2a = false, e2b = false;
        bool e3a = false, e3b = false, e4a = false, e4b = false;
        EdgeWalk(idx, tier, x, y0 - 1, walkX: true, top: true, ref e1a, ref e1b);        // 6f110310
        EdgeWalk(idx, tier, x0 + size, y, walkX: false, top: true, ref e2a, ref e2b);    // 6f10f9b0
        EdgeWalk(idx, tier, x, y0 + size, walkX: true, top: false, ref e3a, ref e3b);    // 6f111040
        EdgeWalk(idx, tier, x0 - 1, y, walkX: false, top: false, ref e4a, ref e4b);      // 6f1117e0
        if (e1b && e2a) Corner(idx, tier, x0 + size, y0 - 1, cornerGateTR);              // 6f1100c0
        if (e2b && e3b) Corner(idx, tier, x0 + size, y0 + size, cornerGateBR);           // 6f110aa0
        if (e3a && e4b) Corner(idx, tier, x0 - 1, y0 + size, cornerGateBL);              // 6f110e80
        if (e4a && e1a) Corner(idx, tier, x0 - 1, y0 - 1, null);                          // 6f1101d0
        // In the legacy base-cell domain, tier 1 represents native L0;
        // the native tier domain handles this tail hook in Expand(tier 0).
        if (!NativeFineMode && tier == 1) ConnTailHook(idx, x, y);
    }

    private bool _flagScratch;   // DAT_6fbc5fe0：递归层 out7 写入槽（native 全局单槽）

    // 边下钻（6f110310/6f10f9b0/6f111040/6f1117e0 同构）：沿边坐标按降层块界推进，
    // 部分挡(-2)→递归细分 + 前进到本层块界；具体态→[mode-2 门]→松弛发射。
    // 标志语义照抄 native：fa=param_6（仅未递归即发射的层写入）、fb=param_7（仅顶层写入）。
    private void EdgeWalk(int idx, int tier, int x, int y, bool walkX, bool top, ref bool fa, ref bool fb)
    {
        int st = Ed40(tier, x, y);
        bool repointed = false;
        while ((uint)st >= 0xFFFFFFFEu)
        {
            if (st != -2) return;                        // -1：放弃该边
            int parentTier = tier;
            tier--;
            int w = walkX ? x : y;
            // 6f110310/6f10f9b0：旧层块起点 + 新层半宽；
            // 按新层对齐会越过父块边界，向不相邻的块发射跨墙边。
            int c = (1 << tier) + ((w >> parentTier) << parentTier);
            int nw = w;
            if (c <= w) { nw = c - (tier == 0 ? 1 : Scale90); c = w; }
            if (walkX)
            {
                if (repointed) EdgeWalk(idx, tier, nw, y, true, top, ref _flagScratch, ref _flagScratch);
                else EdgeWalk(idx, tier, nw, y, true, top, ref fa, ref _flagScratch);
            }
            else
            {
                if (repointed) EdgeWalk(idx, tier, x, nw, false, top, ref _flagScratch, ref _flagScratch);
                else EdgeWalk(idx, tier, x, nw, false, top, ref fa, ref _flagScratch);
            }
            repointed = true;
            if (walkX) x = c; else y = c;
            st = Ed40(tier, x, y);
        }
        if (Scale90 == 2)
        {
            int w = walkX ? x : y;
            bool last = w >= ((w >> tier) << tier) + (1 << tier) - 1;
            bool ok = walkX
                ? (top ? (last ? Leaf520(x, y) : Leaf420(x, y))         // 6f110310：6f110520 / 6f110420
                       : (last ? Leaf1115a0(x, y) : Leaf10fac0(x, y)))  // 6f111040：6f1115a0 / 6f10fac0
                : (top ? (last ? Leaf10fd00(x, y) : Leaf10fac0(x, y))   // 6f10f9b0：6f10fd00 / 6f10fac0
                       : (last ? Leaf111bc0(x, y) : Leaf1118f0(x, y))); // 6f1117e0：6f111bc0 / 6f1118f0
            if (!ok) return;
        }
        TryEnterRecord(idx, st);
        if (tier != 0)
        {
            fb = true;
            if (repointed) _flagScratch = true; else fa = true;
        }
    }

    // 角下钻（6f1100c0/6f110aa0/6f110e80/6f1101d0 同构）：仅降层至具体态单次发射；-1 放弃。
    private void Corner(int idx, int tier, int x, int y, Func<int, int, bool>? gate)
    {
        int st = Ed40(tier, x, y);
        while ((uint)st >= 0xFFFFFFFEu)
        {
            if (st != -2) return;                        // -1：放弃
            tier--;
            st = Ed40(tier, x, y);
        }
        if (Scale90 == 2 && gate != null && !gate(x, y)) return;
        TryEnterRecord(idx, st);
    }

    private bool cornerGateTR(int x, int y) => CellFree(x + 1, y);          // 6f110130
    private bool cornerGateBR(int x, int y) => Leaf10fac0(x, y);            // 6f10fac0
    private bool cornerGateBL(int x, int y) => Leaf1118f0(x, y);            // 6f110e80 内联：目 (x,y+1) 通道态==0

    internal bool CellFree(int x, int y)
    {
        if (!NativeFineMode && !Pyramid.InBase(x, y)) return false;
        var l0 = Pyramid.Levels[0];
        int px = NativeFineMode ? x : x >> 1, py = NativeFineMode ? y : y >> 1;
        return (uint)px < (uint)l0.Width && (uint)py < (uint)l0.Height
            && PyramidLevel.StateOf(l0.Entries[py * l0.Width + px], ChannelShift) == 0;
    }
    private bool Leaf420(int x, int y) => CellFree(x + 1, y);               // 6f110420（=6f110130）
    private bool Leaf1118f0(int x, int y) => CellFree(x, y + 1);            // 6f1118f0
    private bool Leaf10f2d0(int x, int y) => CellFree(x, y);                // 6f10f2d0
    private bool Leaf10fac0(int x, int y)                                   // 6f10fac0：2×2 自由
        => CellFree(x + 1, y) && CellFree(x, y + 1) && CellFree(x + 1, y + 1);
    private bool Leaf520(int x, int y)                                      // 6f110520
        => CellFree(x + 1, y) && CellFree(x + 1, y + 1)
        && (CellFree(x + 1, y + 2) || Leaf10f2d0(x - 1, y));
    private bool Leaf111bc0(int x, int y)                                   // 6f111bc0
        => CellFree(x, y + 1) && CellFree(x + 1, y + 1)
        && (CellFree(x + 2, y + 1) || Leaf10f2d0(x, y - 1));
    private bool Leaf10fd00(int x, int y)                                   // 6f10fd00
    {
        if (!Leaf10fac0(x, y)) return false;
        if (CellFree(x, y - 1) && CellFree(x + 1, y - 1)) return true;
        // 回退支：native 以 uint 语义比界（x-2 / y-2 负值回绕 = 越界）
        int width = NativeFineMode ? Pyramid.Levels[0].Width : Pyramid.BaseWidth;
        int height = NativeFineMode ? Pyramid.Levels[0].Height : Pyramid.BaseHeight;
        if ((uint)(x - 2) >= (uint)width || (uint)(y + 1) >= (uint)height
            || !CellFree(x - 2, y + 1) || !Leaf10f2d0(x - 1, y + 1))
        {
            if ((uint)(x - 1) >= (uint)width || (uint)(y + 1) >= (uint)height) return false;
            if (!CellFree(x - 1, y + 1)) return false;
            if (!Leaf10f2d0(x, y - 1)) return false;
        }
        return true;
    }
    private bool Leaf1115a0(int x, int y)                                   // 6f1115a0
    {
        if (!Leaf10fac0(x, y)) return false;
        if (CellFree(x - 1, y) && CellFree(x - 1, y + 1)) return true;
        int width = NativeFineMode ? Pyramid.Levels[0].Width : Pyramid.BaseWidth;
        int height = NativeFineMode ? Pyramid.Levels[0].Height : Pyramid.BaseHeight;
        if ((uint)(x + 1) >= (uint)width || (uint)(y - 2) >= (uint)height
            || !CellFree(x + 1, y - 2) || !Leaf10f2d0(x + 1, y - 1))
        {
            if ((uint)(x + 1) >= (uint)width || (uint)(y - 1) >= (uint)height) return false;
            if (!CellFree(x + 1, y - 1)) return false;
            if (!Leaf10f2d0(x - 1, y)) return false;
        }
        return true;
    }

    private void TryEnterRecord(int parentId, int childId, int? connectionCost = null)
    {
        var parent = Records[parentId];
        var child = Records[childId];
        int dx = child.X - parent.X, dy = child.Y - parent.Y;
        int newG = parent.G + (connectionCost ?? NativeConstants.StepCost(dx, dy));
        int dxg = child.X - GoalX, dyg = child.Y - GoalY;
        int h = NativeConstants.Heuristic(dxg, dyg);
        if (child.State != -1)
        {
            if (newG >= child.G) return;
            if (child.State == -2) child.VisitCount++;
            else UnbindFromChain(childId);
        }
        else
        {
            int d2 = dxg * dxg + dyg * dyg;
            if (d2 < BestD2) { BestD2 = d2; BestCell = childId; }
        }
        if (childId < CellRecordCount)
        {
            child.ConnIndex20 = ConnIndexOf(childId);
            child.X = childId % Width; child.Y = childId / Width;   // 格记录坐标恒由 id 派生（6f0f3cf0 对位）
        }
        child.Parent = parentId;
        child.G = newG;
        child.H = h;
        child.Flag23 = connectionCost.HasValue ? parent.ConnIndex20 : (byte)0;
        child.VisitCount++;
        child.State = -2;
        child.Link10 = -1;
        Pushes++; _open.Push(newG + h, childId, child.VisitCount);
    }

    private void Expand(int id)
    {
        int w = Width;
        int x = NativeFineMode ? Records[id].X : id % w;
        int y = NativeFineMode ? Records[id].Y : id / w;
        if (Coarse && ArcQuery != null)
        {
            var sides = Placement.Footprint.CoarseSides(ArcQuery, x, y, ArcClass);
            if (ArcQuery.HitSelf) CoarseEarlyStop = true;
            if (sides[0]) TryEnter(id, x - 1, y - 1);   // NW
            if (sides[1]) TryEnter(id, x, y - 1);       // N
            if (sides[2]) TryEnter(id, x + 1, y - 1);   // NE
            if (sides[3]) TryEnter(id, x - 1, y);       // W
            if (sides[4]) TryEnter(id, x + 1, y);       // E
            if (sides[5]) TryEnter(id, x - 1, y + 1);   // SW
            if (sides[6]) TryEnter(id, x, y + 1);       // S
            if (sides[7]) TryEnter(id, x + 1, y + 1);   // SE
            return;                                     // 粗搜全走弧段门控（含正交）
        }
        if (Coarse)
        {
            bool n0 = Passable(x, y - 1), e0 = Passable(x + 1, y), s0 = Passable(x, y + 1), w0 = Passable(x - 1, y);
            if (n0) TryEnter(id, x, y - 1);
            if (e0) TryEnter(id, x + 1, y);
            if (s0) TryEnter(id, x, y + 1);
            if (w0) TryEnter(id, x - 1, y);
            if (n0 && e0) TryEnter(id, x + 1, y - 1);      // FA-F4：无角切（双正交判据）
            if (e0 && s0) TryEnter(id, x + 1, y + 1);
            if (s0 && w0) TryEnter(id, x - 1, y + 1);
            if (w0 && n0) TryEnter(id, x - 1, y - 1);
            return;
        }
        bool n = Probe0N(id, x, y - 1);
        bool e = Probe0E(id, x + 1, y);
        bool s = Probe0S(id, x, y + 1);
        bool wm = Probe0W(id, x - 1, y);
        if (n && e) Probe0Diag(id, x + 1, y - 1, (dx, dy) => CellFree(dx + 1, dy));      // 6f110010+6f110060
        if (e && s) Probe0Diag(id, x + 1, y + 1, (dx, dy) => CellFree(dx + 1, dy + 1));  // 6f110a00+6f110a50
        if (s && wm) Probe0Diag(id, x - 1, y + 1, (dx, dy) => CellFree(dx, dy + 1));     // 6f110dc0 内联
        if (wm && n) Probe0Diag(id, x - 1, y - 1, null);                                  // 6f110190 无门
        ConnTailHook(id, x, y);
    }

    // ── tier0 正交/对角探针（ed40(0) + mode-2 走廊门 + 770；-1 = 不可走）──────────────
    private bool Probe0N(int idx, int nx, int ny)
    {
        int st = Ed40(0, nx, ny);
        if (st == -1) return false;
        if (Scale90 == 2)
        {
            if (!CellFree(nx + 1, ny)) return false;                       // 6f1102b0
            if ((nx & 1) != 0 && Records[st].Tier22 != 0 && !Leaf110490(nx, ny)) return false;
        }
        TryEnterRecord(idx, st);
        return true;
    }
    private bool Probe0E(int idx, int nx, int ny)
    {
        int st = Ed40(0, nx, ny);
        if (st == -1) return false;
        if (Scale90 == 2 && !(CellFree(nx + 1, ny) && CellFree(nx + 1, ny + 1))) return false;   // 6f10f930
        TryEnterRecord(idx, st);
        return true;
    }
    private bool Probe0S(int idx, int nx, int ny)
    {
        int st = Ed40(0, nx, ny);
        if (st == -1) return false;
        if (Scale90 == 2 && !(CellFree(nx, ny + 1) && CellFree(nx + 1, ny + 1))) return false;   // 6f110fc0
        TryEnterRecord(idx, st);
        return true;
    }
    private bool Probe0W(int idx, int nx, int ny)
    {
        int st = Ed40(0, nx, ny);
        if (st == -1) return false;
        if (Scale90 == 2)
        {
            if (!CellFree(nx, ny + 1)) return false;                       // 6f1116e0 内联
            if ((ny & 1) != 0 && Records[st].Tier22 != 0 && !Leaf111b30(nx, ny)) return false;
        }
        TryEnterRecord(idx, st);
        return true;
    }
    private bool Probe0Diag(int idx, int nx, int ny, Func<int, int, bool>? gate)
    {
        int st = Ed40(0, nx, ny);
        if (st == -1) return false;
        if (Scale90 == 2 && gate != null && !gate(nx, ny)) return false;
        TryEnterRecord(idx, st);
        return true;
    }
    private bool Leaf110490(int x, int y) => CellFree(x + 1, y - 2) || CellFree(x - 1, y);   // 6f110490
    private bool Leaf111b30(int x, int y) => CellFree(x - 2, y + 1) || CellFree(x, y - 1);   // 6f111b30

    private void ConnTailHook(int id, int x, int y)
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

    private int Step(int dx, int dy)
    {
        if (!Coarse) return NativeConstants.StepCost(dx, dy);
        return (dx != 0 && dy != 0) ? 21 : 15;    // FA-G1：粗搜直 15 / 斜 21
    }

    private bool Passable(int x, int y)
    {
        return !BaseCellBlocked(x, y);
    }                                                                      // 由 tier 块级扩展消费

    private bool BaseCellBlocked(int x, int y)
    {
        if (Coarse) return NativeCellQuery.Probe(Pyramid, x, y, QueryMask).Blocked;
        // The 1:1 fixture uses this engine without the native fine-tier domain.
        if (!Pyramid.InBase(x, y)) return true;
        if ((Pyramid.GetBaseCell(x, y) & QueryMask & 0xff000000u) != 0) return true;
        return false;
    }

    private void TryEnter(int parentId, int x, int y, int? stepCost = null)
    {
        int w = Width;
        int hgt = Pyramid.BaseHeight;
        if ((uint)x >= (uint)w || (uint)y >= (uint)hgt) return;   // EP-X3: y 界 = 高度
        int id = y * w + x;                                     // EP-X3 转置修正
        var parent = Records[parentId];
        var child = Records[id];

        int gx = x - (parentId % w), gy = y - (parentId / w);
        int newG = parent.G + (stepCost ?? Step(gx, gy));
        int dxg = x - GoalX, dyg = y - GoalY;
        int h = Coarse ? NativeConstants.OctileHeuristic(dxg, dyg) : NativeConstants.Heuristic(dxg, dyg);

        if (child.State != -1)                    // native：node[+0xc] != -1（-2 在堆 / ≥-3 扩展链）
        {
            if (newG >= child.G) return;          // 卫门：CMP newG,node.G; JNC 弃
            if (child.State == -2) child.VisitCount++;   // 在堆 → 失效旧堆项（重推）
            else UnbindFromChain(id);             // EP-X3：闭合/链上节点重开 → 6f110920 解绑
        }
        else
        {
            int d2 = dxg * dxg + dyg * dyg;
            if (d2 < BestD2) { BestD2 = d2; BestCell = id; }
        }
        child.Parent = parentId;
        child.X = x; child.Y = y;
        child.G = newG;
        child.H = h;
        child.Flag23 = stepCost.HasValue ? parent.ConnIndex20 : (byte)0;
        child.ConnIndex20 = ConnIndexOf(id);
        child.VisitCount++;
        child.State = -2;
        child.Link10 = -1;
        Pushes++; _open.Push(newG + h, id, child.VisitCount);
    }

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
