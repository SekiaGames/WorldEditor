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
    public int Link10 = -1;     // +0x10（扩展链 next，native 用链式回溯）
    public int G;               // +0x14（24 单位步长累计）
    public int H;               // +0x18（24·到目标欧氏，isqrt(576·d²)）
    public int Parent = -1;     // +0x1c
    public byte Flag23;         // +0x23
    public byte ConnIndex20;    // +0x20 连接点下标（0=无；索引域 1..0xff，细搜专属 §7.1.1）
    public byte Tier22;         // +0x22 层号（0=最细层；≠0 = 块记录，块级扩展 6f110c20）
    public int X, Y;            // 格坐标（格记录 = y*宽+x 反推；块记录 = 6f110640 装入的查询代表格）
}

// 带惰性失效的二叉最小堆 —— FUN_6f0f49a0/6f0f4b50（键 = g+h，次键 = VisitCount）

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
    public SearchRecord[] Records;       // [this+0x5c] 0x24 请求表
    public int CellStart = -1;           // [this+0xc4]（起点记录 id —— 经 Ed40(0) 爬层，开放区 = 块记录）
    public int CellGoal = -1;            // [this+200]（目标记录 id，同上；主循环目标测试）
    public int GoalX, GoalY;             // [this+0xbc/0xc0] 目标细格坐标（h 基准）
    public int ExpandBudget = 400;       // [this+0x98] ← 每搜由 6f111380 从 [Route+0x86] 装入

                                         // （EP-Y10 勘误：CLrPath ctor 6f11204a 0x19002bc 小端

                                         //   ⇒ [+0x84]=0x2bc=700 粗 / [+0x86]=0x190=400 细；本类 = 细搜引擎）

    public int Expanded;                 // [this+0x9c]
    // Acc+0xa0: 10f180 counts connector sentinels in the reconstructed chain.
    // This describes the installed result, not connectors merely visited by A*.
    public int ReconstructedConnectorCount { get; private set; }
    public int Generation;               // [this+0x2c]
    public int BestD2 = int.MaxValue;    // [this+0xcc] 离目标最近未访问节点
    public int BestCell = -1;            // [this+0xd0]
    public int ChainTail94 = -3;         // EP-X3：[this+0x94] 扩展链尾（FUN_6f110920；哨兵 -3）
    public const int ChainSentinel = -3;
    public bool Coarse;                  // FA-G1：粗搜度量（15·octile / 直 15 斜 21），默认细搜（24·欧氏）
    public bool NativeFineMode;          // 原版 tier0=L0 动态记录域；与 Coarse 互斥
    public Placement.PlacementQuery ArcQuery;  // FA-G1：粗搜弧段掩码脚印门控
    public int ArcClass;                       // 尺寸档（决定弧参数与掩码表）
    // 搜索核 Review 批 1：原版展开后读 sys+0xcc，置位即返回当前节点（粗搜早停）。
    // 写入链（置旗方）留第 2 批核实；默认 false = 无早停。
    public bool CoarseEarlyStop;

    public NodeHeap _open = new();
    private int _lastExpanded = -3;       // [engine+0x94] 扩展链头（6f110980 初始化 -3）
    public int Pushes;
    public Action<string> DiagnosticAllocTrace;
    private readonly Core.PyramidCtx _ctx = new();   // 惰性初始化域（每引擎一份，native Acc 自有）
    [StaticField]
    private static int _engineSeq;
    private readonly int _engineId = ++_engineSeq;   // 版本戳混入引擎序号（共享金字塔防跨引擎碰撞）

    // Acc+0x3c 连接点表（0xc/项 {flag,x,y}，索引域 1..0xff；框架侧 6f031030/6f0312e0/6f031370 维护）
    private readonly List<(int flag, int x, int y)> _connections = new();
    public List<(int flag, int x, int y)> Connections
        => NativeFineMode ? Pyramid.NativeConnections : _connections;
    private readonly Dictionary<int, byte> _connCells = new();   // 格 id → 下标（节点 +0x20 装载源）
    public void SetConnection(int index, int flag, int x, int y)
    {
        while (Connections.Count <= index) Connections.Add(default);
        Connections[index] = (flag, x, y);
    }
    // 节点 +0x20 装载源：该格展开时跳往 Connections[idx]（宿主格绑定，FUN_6f031370 族对位）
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

    // [Acc+0x90] = 1 << (113380 尺寸档 >> 1)；==2 时块级扩展走 2×2 走廊门
    public int Scale90 = 1;
    // [Acc+0xd4] = 2×通道档（6f111380 param_2 = (arg>>30&3)*2，上游 6f113380 读 [CLrPath+0x88]>>30；
    // 烘焙 4 通道 × 2bit，搜索读选定通道）。默认 0 = 通道 0。
    public int ChannelShift = 0;
    // [Acc+0xd8]（6f111380 param_7）：≠0 时块记录创建装载 entry byte6 连接点下标（FUN_6f110640）
    public int ConnGateD8 = 1;
    public int CellRecordCount => NativeFineMode ? 0 : Width * Pyramid.BaseHeight;   // 原版模式所有记录均追加

    // FA-F2 FUN_6f111380：入口判。返回 1=平凡（同格），2=异步搜索启动，0=不可走。
    // 占位查询（防重叠：搜索绕开异簇占位格）；Stamp = 发起单位簇戳（同簇豁免）
    public uint QueryMask = 0x0F000001u; // Route+0x9c：低位匹配 Presence，高位匹配地形

    public int Begin(CellPos from, CellPos to, int sizeClassMask, int timestamp)
    {
        _open = new NodeHeap();
        Expanded = 0;
        ReconstructedConnectorCount = 0; // 110980 clears Acc+0xa0 for every search.
        BestD2 = int.MaxValue;
        BestCell = -1;
        _lastExpanded = -3;
        ChainTail94 = ChainSentinel;
        CoarseEarlyStop = false;              // sys+0xcc 每搜复位（Review 批 1 差异 2）
        if (Coarse && ArcQuery != null) ArcQuery.HitSelf = false;
        Generation++;
        // 细搜惰性初始化域（native Acc 自有 +0x2c/+0x6c/6f110640）：戳 = 代数、id16 游标 = 格记录数。
        // 共享金字塔条目靠版本比对自愈（跨引擎交错安全）。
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
            // 搜索核 Review 批 1：原版粗搜入口起终不同格时仍将起点入堆（被挡起点不平凡化，
            // 靠搜索自然失败/partial）；同格仍返 1。调用方前置门留第 2 批确认。
        }
        else
        {
            // 6f111380：起/终点经 FUN_6f10ed40(0) 爬层解析 —— 开放区坍缩到块记录（层级图入口）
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

        // FUN_6f10eed0：源入堆（+0x20 = 连接点下标装载，6f0f3cf0 对位；块记录 +0x20 已于建档时装载）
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

    // FA-F3 FUN_6f1106a0：泵。返回完成节点 id（搜索成功）或 -1（未完）。
    public int Pump()
    {
        // Acc+0x8c 是 1-based 堆槽数；native 的 >1 等价于这里还有有效节点。
        while (_open.Count > 0)
        {
            Expanded++;                                   // 搜索核 Review 批 1：原版先计数再比较（INC → CMP JAE）
            if (Expanded > ExpandBudget) return -1;       // 耗尽时计数 = 701/401（多一次增量，第 701 次未展开）
            var (id, visit) = _open.Pop();
            ref SearchRecord rec = ref Records[id];
            if (rec.VisitCount != visit) continue;    // 惰性失效跳过
            rec.State = -1; rec.Link10 = -1; rec.VisitCount++;   // native 瞬态（6f1106a0）
            if (id == CellGoal) return id;
            // FUN_6f1106a0 分派：rec+0x22 tier==0 → 6f110b20 逐格；≠0 → 6f110c20 块级扩展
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
            // FUN_6f10ee80：扩展后覆写为闭合态（native 写扩展链前驱 id，非 -1）→ g 卫门自此生效
            // EP-X3：扩展链追加（native [+0xc]=链尾 prev、[+0x10]=哨兵 -3）
            rec.State = ChainTail94;
            rec.Link10 = -1;                          // FUN_6f10ee80：扩展节点 next=0xffffffff（链尾）
            if (ChainTail94 != ChainSentinel) Records[ChainTail94].Link10 = id;
            ChainTail94 = id;
        }
        return -1;
    }

    // FUN_6f110920（EP-X3）：扩展链解绑 —— 双向链 {+0xc=prev, +0x10=next}，
    // 头哨兵 prev=-3、尾由 [this+0x94] 指向；解绑时 visit++ 失效旧堆项。
    private void UnbindFromChain(int id)
    {
        ref SearchRecord rec = ref Records[id];
        int next = rec.Link10;                    // [+0x10] = next
        int prev = rec.State;                     // [+0xc] = prev
        rec.VisitCount++;
        rec.State = -1;
        rec.Link10 = -1;
        if (next == -1) ChainTail94 = prev;       // 尾被解绑 → 链尾前移
        else Records[next].State = prev;          // next.prev = prev
        if (prev != ChainSentinel) Records[prev].Link10 = next;   // prev.next = next（头哨兵跳过）
    }

    // 独立基础格节点域的既有适配：tier0 用基础查询格；tier≥1 映射至 L(tier-1)。
    // 原版 tier0 直接索引 L0（见 Pyramid.ResolveNativeTier）；迁移须连同节点 id、
    // 记录分配和航点坐标一起进行，不能只替换这里的解析调用。
    // 返回：-1 不可达 / -2 部分挡需下钻 / ≥0 = 记录 id（块记录已由钩子建档）。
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

    // FUN_6f110640 对位：块记录追加建档（id16 ≥ 格记录数；tier/代表格坐标/连接点字节）。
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

    // ── FUN_6f110c20：tier≠0 块级扩展 ─────────────────────────────────────────────
    // 主函数：块边界四边发射（边=分亚块链式下钻）+ 四角（双邻边下钻标志门控）。
    // [Acc+0x90]==2（2×2 脚印档）：代表格钳到块内 -2 + 边/角走廊门叶。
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
            // 原版递归后将 param_6 改指 DAT_6fbc5fe0；同一边的后续递归
            // 不得再写调用方的角门标志 fa。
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

    // ── mode-2 门叶（[Acc+0x90]==2 走廊探针；6f10f2d0 等读 tier0 选定通道态）──
    // 兼容图使用基础格坐标；原版细搜图直接使用 L0 坐标。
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

    // FUN_6f110770 对位（块松弛）：f 候选 = 父.g + isqrt(576·Δ²)（泛化步长），
    // h = isqrt(576·到目标 Δ²)；不写 +0x20（连接点只在建档时装载）。门控与 TryEnter 同构。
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

    // FA-F4：无角切 8 邻域（FUN_6f110b20）
    private void Expand(int id)
    {
        int w = Width;
        int x = NativeFineMode ? Records[id].X : id % w;
        int y = NativeFineMode ? Records[id].Y : id / w;   // 原版动态 id 不编码坐标
        if (Coarse && ArcQuery != null)
        {
            // FA-G1 FUN_6f0f7ec0：四方向变体（按尺寸档掩码表硬编码，位序 = 6f0f5460 环周走查）
            var sides = Placement.Footprint.CoarseSides(ArcQuery, x, y, ArcClass);
            if (ArcQuery.HitSelf) CoarseEarlyStop = true; // 0f5100: rec == Sys+0xa8 → Sys+0xcc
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
        // 细搜 = FUN_6f110b20：四正交探针（ed40(0) 爬层坍缩 + [mode-2 门] + 770 松弛），
        // 先行；对角 NE→SE→SW→NW 后行（tie 序据此），门控 = 相邻正交。
        bool n = Probe0N(id, x, y - 1);
        bool e = Probe0E(id, x + 1, y);
        bool s = Probe0S(id, x, y + 1);
        bool wm = Probe0W(id, x - 1, y);
        if (n && e) Probe0Diag(id, x + 1, y - 1, (dx, dy) => CellFree(dx + 1, dy));      // 6f110010+6f110060
        if (e && s) Probe0Diag(id, x + 1, y + 1, (dx, dy) => CellFree(dx + 1, dy + 1));  // 6f110a00+6f110a50
        if (s && wm) Probe0Diag(id, x - 1, y + 1, (dx, dy) => CellFree(dx, dy + 1));     // 6f110dc0 内联
        if (wm && n) Probe0Diag(id, x - 1, y - 1, null);                                  // 6f110190 无门
        ConnTailHook(id, x, y);   // 尾钩 = 细搜专属（+0x20 粗搜核零读者，§7.1.1）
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

    // FUN_6f110b20 尾钩（param_5 = 节点+0x20）：flag&1 且异格 → 6f111af0（可走性判 → 6f111970 松弛）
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

    // FUN_6f110770：打分/入堆（EP-F asm 定案）；stepCost 覆写 = 连接跳连边（6f111970 g+1）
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

        // FA-V10 修正（FUN_6f10ee80 证据）：State==-1 仅=未入堆（瞬态 -1 在扩展后被覆写为闭合态）。
        // 卫门对在堆(-2)与闭合(1)都生效：newG>=G → 弃（CMP ESI,[ebx+0x14]; JNC）。
        // State==-2 额外 VisitCount++ 失效旧堆项（[ebx+8]++）；闭合更优 g = 标准 A* 重开。
        if (child.State != -1)                    // native：node[+0xc] != -1（-2 在堆 / ≥-3 扩展链）
        {
            if (newG >= child.G) return;          // 卫门：CMP newG,node.G; JNC 弃
            if (child.State == -2) child.VisitCount++;   // 在堆 → 失效旧堆项（重推）
            else UnbindFromChain(id);             // EP-X3：闭合/链上节点重开 → 6f110920 解绑
        }
        else                                     // 未入堆 → best-node 跟踪（[this+0xcc/0xd0]），含目标节点
        {
            int d2 = dxg * dxg + dyg * dyg;
            if (d2 < BestD2) { BestD2 = d2; BestCell = id; }
        }
        child.Parent = parentId;
        child.X = x; child.Y = y;
        child.G = newG;
        child.H = h;
        // 6f111970@6f111a3e..45：跳连松弛把父节点 +0x20 复制到子节点 +0x23。
        // 10f180 只在该值非零时追加 (0, float(flag)) 特殊槽。
        child.Flag23 = stepCost.HasValue ? parent.ConnIndex20 : (byte)0;
        child.ConnIndex20 = ConnIndexOf(id);       // +0x20 装载（6f0f3cf0 对位）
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

    // FUN_6f0f4520：粗搜沿 parent 链从终点向起点追加格心，随后整拷精确起点；
    // 仅当首槽与目标经 053a90→052f30 量化后同格，才整拷精确目标。
    // 参数和返回值均处于原生搜索格坐标系；世界单位换算由调用者处理。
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

    // FUN_6f10f180：细层结果的原生 8 字节槽顺序（目标节点 → 父链 → 起点）。
    // 普通节点追加坐标+偏移；+0x23 非零时再追加 (0, float(flag)) 特殊槽；首末点被实参覆写。
    // 独立移动消费仍用 BuildPath；此表用于核对并为 112460/114230 的完整移植保留信息。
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
