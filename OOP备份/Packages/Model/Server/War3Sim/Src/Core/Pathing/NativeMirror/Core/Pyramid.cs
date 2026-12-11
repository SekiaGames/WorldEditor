using System;
using System.Collections.Generic;
namespace ET.StandalonePathing.Core;

// 基础查询栅格（4B/格：高字节静态标志 | 低24位记录链首）与四层金字塔（8B/目）分离 —— spec §5.1。
// 金字塔层记录 = {dword0=惰性初始化戳, dword1(低16=id16 | byte6=connector | 高字节=4×2bit 通道态)}；
// 通道 c 的 2bit 在 dword1 的 bits (31-2c, 30-2c)（烘焙写者 6f109830 shift=0/2/4/6；
// 读侧统一 (word<<[Acc+0xd4]) & 0xC0000000，[Acc+0xd4]=(arg>>30&3)*2=2×通道档）。

[ET.EnableClass]
public sealed class PyramidLevel
    {
    public int Width, Height;
    public ulong[] Entries;           // 8B/目（6f10ed40: base + (y*宽+x)*8）
    public readonly CellRecordTable Records = new();   // [lvl+0x78] 槽表
    public int VisitStamp;            // [lvl+0xb4] 访问戳计数器

    // 通道态位读取：shift = 2×通道档（0/2/4/6 = [Acc+0xd4] 原值）。
    // native 原式 = (dword1 << [Acc+0xd4]) & 0xC0000000（dword1 = entry 中 32 位），
    // ulong 右移等价式 = (entry >> (62 - shift)) & 3。
    public static int StateOf(ulong entry, int shift) => (int)((entry >> (62 - shift)) & 3);
}

// 惰性初始化上下文（native = Acc 自有 +0x2c 戳 / +0x6c id 游标 / 6f110640 建档 —— 版本域每引擎
// 一份，共享金字塔条目靠版本比对自愈）。引擎持私有 ctx；测试直驱时用 Pyramid 默认 Ctx。


[ET.EnableClass]
public sealed class PyramidCtx
    {
    public int Stamp2c;
    public int IdSource6c;          // 块分配计数器（entry id16 = 低16位；native 16 位域同限）
    public int BlockBase;           // 块记录索引基址（实现格记录按格 id 索引，块记录 = BlockBase + id16）
    public Func<int, int, int, int, int, int>? BlockRecordAlloc;   // (id16, tier, x, y, connector字节)
}
[EnableClass]


public sealed class Pyramid
{
    public const int LevelCount = 4;
    public readonly PyramidLevel[] Levels = new PyramidLevel[LevelCount];
    // Native CLrPathingAcc connection descriptors are shared by all fine requests.
    public readonly List<(int flag, int x, int y)> NativeConnections = new();

    // 基础查询栅格（与金字塔分离的承载者，§5.1/§5.2：L_k 格 = 基础格坐标 >> (k+1)，尺度 2/4/8/16）
    public int BaseWidth, BaseHeight;
    public uint[] BaseCells;
    public readonly CellRecordTable BaseRecords = new();   // 基础格记录链槽表
    public uint[] BaseDirtyWords = Array.Empty<uint>();    // [grid+0x98]，kind 0 插入置位
    public int BaseRecordCount;                             // [grid+0xb0]
    public uint BaseFreeHead = 0xFFFFFFu;                   // [grid+0xac]，低 24 位空闲槽链
    public int VisitStamp;                                 // 基础栅格访问戳 [lvl+0xb4 对]

    public PyramidCtx Ctx = new();     // 默认上下文（测试直驱；引擎传自有 ctx）
    public bool BakePending;           // 重烘脏标记（占位变更后延迟到泵首统一冲刷）

    public PyramidLevel Level(int l) => Levels[l];
    public bool InBase(int x, int y) => (uint)x < (uint)BaseWidth && (uint)y < (uint)BaseHeight;
    public uint GetBaseCell(int x, int y) => BaseCells[y * BaseWidth + x];

    // FUN_6f0fa140：低 24 位头插记录，静态高字节原样保留。
    // PathTex 的 kind 0 标记待烘格；kind 1 只入链（调用方可另行触发重烘）。
    public int InsertBaseRecord(int x, int y, CellRecordTable.Record record, byte kind)
    {
        if (!InBase(x, y)) throw new ArgumentOutOfRangeException(nameof(x));
        int index = y * BaseWidth + x;
        uint oldCell = BaseCells[index];
        int id;
        if (BaseFreeHead != 0xFFFFFFu)
        {
            id = (int)BaseFreeHead;
            ref var free = ref BaseRecords.Get(id);
            BaseFreeHead = free.Dword0 & 0xFFFFFFu;
            free.Ptr = record;
        }
        else id = BaseRecords.Alloc(kind, record);
        ref var slot = ref BaseRecords.Get(id);
        slot.Dword0 = ((uint)kind << 24) | (oldCell & 0xFFFFFFu);
        BaseCells[index] = (oldCell & 0xFF000000u) | (uint)id;
        BaseRecordCount++;
        record.RefCount3c++;
        if (kind == 0)
        {
            if (BaseDirtyWords.Length <= (index >> 5))
                Array.Resize(ref BaseDirtyWords, ((BaseWidth * BaseHeight) >> 5) + 1);
            BaseDirtyWords[index >> 5] |= 1u << (index & 31);
            BakePending = true;
        }
        return id;
    }

    // FUN_6f0fa240 的记录失效标记。外部对象池释放与区域差分由属主处理。
    public void InvalidateBaseRecord(CellRecordTable.Record record) => record.Stamp38 = -1;

    // FUN_6f0fa720：全基础格扫描；先处理访问戳溢出，再逐格清退失效记录。
    public void SweepAllBaseCells()
    {
        if ((uint)VisitStamp > 0x7FFFFFFFu) VisitStamp = 0;
        for (int index = 0; index < BaseWidth * BaseHeight; index++)
            SweepBaseCell(index % BaseWidth, index / BaseWidth);
    }

    // FUN_6f0fa8e0：预算不足时各抽样相同次数的脏字和基础格。
    // 两组随机浮点由调用方提供，便于与原版相同的抽样序列逐字段复核。
    public void SweepBaseBudget(uint requested, ReadOnlySpan<float> dirtyDraws,
        ReadOnlySpan<float> cellDraws)
    {
        if ((uint)VisitStamp > 0x7FFFFFFFu) VisitStamp = 0;
        int count = (int)Math.Min(requested, 256u);
        if (count >= BaseDirtyWords.Length)
        {
            SweepAllBaseCells();
            return;
        }
        if (dirtyDraws.Length < count || cellDraws.Length < count)
            throw new ArgumentException("Expected one draw per sampled dirty word and cell");
        for (int i = count - 1; i >= 0; i--)
        {
            int wordIndex = DrawIndex(dirtyDraws[i], BaseDirtyWords.Length);
            if (BaseDirtyWords[wordIndex] != 0) FlushBaseDirtyWord(wordIndex);
        }
        for (int i = count - 1; i >= 0; i--)
        {
            int cellIndex = DrawIndex(cellDraws[i], BaseWidth * BaseHeight);
            SweepBaseCell(cellIndex % BaseWidth, cellIndex / BaseWidth);
        }
    }

    private static int DrawIndex(float draw, int length)
    {
        if (!float.IsFinite(draw) || draw < 0f || draw >= 1f)
            throw new ArgumentOutOfRangeException(nameof(draw));
        return Math.Min((int)(draw * length), length - 1);
    }

    // FUN_6f0fa7b0：单基础格链扫描。type 0 清退；type 1 仅在本轮访问戳
    // 尚未标记且记录有效时保留。回收槽头插空闲链，不在此消费脏位。
    public void SweepBaseCell(int x, int y)
    {
        if (!InBase(x, y)) throw new ArgumentOutOfRangeException(nameof(x));
        int index = y * BaseWidth + x;
        uint id = BaseCells[index] & 0xFFFFFFu;
        if (id == 0xFFFFFFu) return;
        int stamp = ++VisitStamp;
        uint previous = 0xFFFFFFu;
        while (id != 0xFFFFFFu)
        {
            ref var slot = ref BaseRecords.Get((int)id);
            uint next = slot.Dword0 & 0xFFFFFFu;
            byte kind = (byte)(slot.Dword0 >> 24);
            var record = kind == 2 ? null : slot.Ptr;
            bool keep = kind == 1 && record != null
                && record.Stamp38 != -1 && record.Stamp38 != stamp;
            if (keep)
            {
                record!.Stamp38 = stamp;
                previous = id;
            }
            else
            {
                if (previous == 0xFFFFFFu)
                    BaseCells[index] = (BaseCells[index] & 0xFF000000u) | next;
                else
                {
                    ref var predecessor = ref BaseRecords.Get((int)previous);
                    predecessor.Dword0 = (predecessor.Dword0 & 0xFF000000u) | next;
                }
                slot.Dword0 = (slot.Dword0 & 0xFF000000u) | BaseFreeHead;
                BaseFreeHead = id;
                BaseRecordCount--;
                if (record != null)
                {
                    record.RefCount3c--;
                    if (record.Stamp38 != -1) record.Stamp38 = stamp;
                }
                // Native free slots keep an inert raw pointer. A managed slot
                // must release its strong reference after unlinking or removed
                // world units stay rooted until this particular slot is reused.
                slot.Ptr = null;
            }
            id = next;
        }
    }

    // FUN_6f0fa760：按一个脏字的置位格逐个扫描，完成后清该脏字。
    public void FlushBaseDirtyWord(int wordIndex)
    {
        if ((uint)wordIndex >= (uint)BaseDirtyWords.Length)
            throw new ArgumentOutOfRangeException(nameof(wordIndex));
        uint bits = BaseDirtyWords[wordIndex];
        int index = wordIndex << 5;
        while (bits != 0)
        {
            if ((bits & 1u) != 0 && index < BaseCells.Length)
                SweepBaseCell(index % BaseWidth, index / BaseWidth);
            bits >>= 1;
            index++;
        }
        BaseDirtyWords[wordIndex] = 0;
    }

    // FUN_6f0fa680：顺序遍历全部脏字，只冲刷非零字。
    public void FlushAllBaseDirtyWords()
    {
        if ((uint)VisitStamp > 0x7FFFFFFFu) VisitStamp = 0;
        for (int wordIndex = 0; wordIndex < BaseDirtyWords.Length; wordIndex++)
            if (BaseDirtyWords[wordIndex] != 0)
                FlushBaseDirtyWord(wordIndex);
    }

    // FUN_6f046c80 的格内路由：像素低字节与各对象 +0x34 掩码相交后逐个写入。
    // 世界点夹取和 world→cell 换算由调用方提供，返回命中对象的原始顺序索引。
    public List<int> InsertPathTexPixel(int x, int y, byte pixel,
        IReadOnlyList<CellRecordTable.Record> receivers, byte kind = 0)
    {
        var matched = new List<int>();
        for (int i = 0; i < receivers.Count; i++)
            if ((receivers[i].Mask34 & pixel) != 0)
            {
                InsertBaseRecord(x, y, receivers[i], kind);
                matched.Add(i);
            }
        return matched;
    }

    // 6f108780 stamps byte +6 in the 2x2 layer; 6f1086b0 then rebakes
    // ancestors so a marked open entry is not folded into a coarser block.
    public void SetConnectionMarker(int cellX, int cellY, byte index)
    {
        if (!InBase(cellX, cellY)) return;
        int x = cellX >> 1, y = cellY >> 1;
        StampConnectionEntries(x, y, x + 1, y + 1, index);
    }

    // 6f108780 writes +6 over a clipped, half-open layer-entry rectangle.
    // Coordinates here are already converted to L0 entry units by its caller.
    public void StampConnectionEntries(int left, int top, int right, int bottom, byte index)
    {
        var l0 = Levels[0];
        left = Math.Max(0, left); top = Math.Max(0, top);
        right = Math.Min(l0.Width, right); bottom = Math.Min(l0.Height, bottom);
        if (left >= right || top >= bottom) return;
        for (int y = top; y < bottom; y++)
            for (int x = left; x < right; x++)
            {
                int entryId = y * l0.Width + x;
                ulong entry = l0.Entries[entryId];
                l0.Entries[entryId] = (entry & ~(0xFFUL << 48)) | ((ulong)index << 48);
            }
        Bake();
    }

    // 6f041c60 floors world rectangle edges and adds one to the two upper
    // edges. 6f041860 multiplies by level+0x68, then 6f1081d0 repeats the
    // floor / upper+1 conversion before 6f108780 stamps L0 entries.
    public void StampConnectionWorldRect(float minX, float minY, float maxX, float maxY,
        float inverseLevelScale, byte index)
        => StampConnectionWorldRect(minX, minY, maxX, maxY, inverseLevelScale, index,
            int.MinValue, int.MinValue, int.MaxValue, int.MaxValue);

    // 6f1086b0 clamps the first integer rectangle to geometry descriptor
    // +0x54..+0x60 before the level-scale conversion. Bounds are half-open.
    public void StampConnectionWorldRect(float minX, float minY, float maxX, float maxY,
        float inverseLevelScale, byte index,
        int clipLeft, int clipTop, int clipRight, int clipBottom)
    {
        if (!float.IsFinite(inverseLevelScale) || inverseLevelScale <= 0f) return;
        int worldLeft = Math.Max((int)MathF.Floor(minX), clipLeft);
        int worldTop = Math.Max((int)MathF.Floor(minY), clipTop);
        int worldRight = Math.Min((int)MathF.Floor(maxX) + 1, clipRight);
        int worldBottom = Math.Min((int)MathF.Floor(maxY) + 1, clipBottom);
        if (worldLeft >= worldRight || worldTop >= worldBottom) return;
        int left = (int)MathF.Floor(worldLeft * inverseLevelScale);
        int top = (int)MathF.Floor(worldTop * inverseLevelScale);
        int right = (int)MathF.Floor(worldRight * inverseLevelScale) + 1;
        int bottom = (int)MathF.Floor(worldBottom * inverseLevelScale) + 1;
        StampConnectionEntries(left, top, right, bottom, index);
    }

    // 工厂：基础栅格 + 四层（ceil 减半链，L0=2×）+ 全量烘焙（FUN_6f030ed0(NULL) 对位）
    public static Pyramid Create(int width, int height, uint[]? cells = null)
    {
        var py = new Pyramid { BaseWidth = width, BaseHeight = height,
            BaseCells = Normalize(cells, width * height),
            // FUN_6f0f9930: dirty vector length = (cellCount >> 5) + 1.
            BaseDirtyWords = new uint[((width * height) >> 5) + 1] };
        int w = width, h = height;
        for (int k = 0; k < LevelCount; k++)
        {
            w = (w + 1) >> 1; h = (h + 1) >> 1;
            py.Levels[k] = new PyramidLevel { Width = w, Height = h, Entries = new ulong[w * h] };
        }
        py.Bake();
        return py;
    }

    private static uint[] Normalize(uint[]? cells, int n)
    {
        var arr = cells ?? new uint[n];
        for (int i = 0; i < arr.Length; i++)
            if (arr[i] == 0u) arr[i] = 0xFFFFFFu;   // 空格 = 0xFFFFFF（0 是合法记录 id）
        return arr;
    }

    // native ed40 tier0 支的爬层（tier 1..3 = 实现 L0..L2）：首非零祖先断（部分挡也算非零），
    // 全零 → 坍缩到最粗零态块（戳+建档钩子）；否则留在格记录（native tier0 恒不返 -2）。
    public int ClimbCoarsest(int x, int y, int fallbackId, PyramidCtx? ctx = null, int shift = 0)
    {
        ctx ??= Ctx;
        ulong cur = 0;
        int cl = -1;
        for (int l = 0; l <= 2; l++)
        {
            var lvl = Levels[l];
            if (lvl?.Entries == null) break;
            int px = x >> (l + 1), py = y >> (l + 1);
            if ((uint)px >= (uint)lvl.Width || (uint)py >= (uint)lvl.Height) break;   // native 无符号界检（负值回绕）
            ulong e = lvl.Entries[py * lvl.Width + px];
            if (PyramidLevel.StateOf(e, shift) != 0) break;
            cur = e; cl = l;
        }
        if (cl < 0) return fallbackId;
        if ((int)(cur & 0xFFFFFFFFu) != ctx.Stamp2c)
        {
            int id16 = (int)((uint)ctx.IdSource6c & 0xFFFFu);
            ctx.IdSource6c++;
            cur = (cur & 0xFFFF000000000000UL)
                | ((ulong)(uint)id16 << 32)
                | (uint)ctx.Stamp2c;
            var rl = Levels[cl];
            int px = x >> (cl + 1), py = y >> (cl + 1);
            rl.Entries[py * rl.Width + px] = cur;
            ctx.BlockRecordAlloc?.Invoke(id16, cl + 1, x, y, (int)(cur >> 48 & 0xFF));
        }
        return ctx.BlockBase + (int)(cur >> 32 & 0xFFFF);
    }

    // FUN_6f10ed40 多层级格解析（EP-X3 逐支 + 块级扩展 EP 修正）：
    // ① 索引 (y*宽+x)、L_k 坐标 = 基础格 >> (k+1)；② 态 0b01(全挡)→-1；
    // ③ 0b10(部分挡)→-2（实现层号恒 = native tier≥1；native tier0 无对应层，格支由引擎直查）；
    // ④ 向上穿层只经过零态目，首非零祖先断（native 爬层封顶 tier3 = 实现 L2）；
    // ⑤ 惰性初始化 entry[0]=戳、entry+4 低16=id16（字赋值）+ 建档钩子；⑥ 返回 id16。
    public int ResolveCell(int level, int x, int y, out int outLevel, PyramidCtx? ctx = null, int shift = 0)
    {
        ctx ??= Ctx;
        outLevel = level;
        int gridShift = level + 1;
        var lvl = Levels[level];
        int ux = x >> gridShift, uy = y >> gridShift;
        if (lvl?.Entries == null || (uint)ux >= (uint)lvl.Width || (uint)uy >= (uint)lvl.Height)
            return -1;                                   // native 无符号界检（负值回绕 = 越界）
        ulong cur = lvl.Entries[uy * lvl.Width + ux];
        int cl = level;
        int st = PyramidLevel.StateOf(cur, shift);
        if (st == 1) return -1;
        if (st == 2) return -2;
        for (int l = level + 1; l <= 2; l++)
        {
            var up = Levels[l];
            if (up?.Entries == null) break;
            int px = x >> (l + 1), py = y >> (l + 1);
            if (px >= up.Width || py >= up.Height) break;
            ulong e = up.Entries[py * up.Width + px];
            if (PyramidLevel.StateOf(e, shift) != 0) break;
            cur = e; cl = l;
        }
        outLevel = cl;
        if ((int)(cur & 0xFFFFFFFFu) != ctx.Stamp2c)
        {
            // FUN_6f110640：entry[0]=戳（赋值）；entry+4 低16=id16（字赋值，保留 connector+态位）
            int id16 = (int)((uint)ctx.IdSource6c & 0xFFFFu);
            ctx.IdSource6c++;
            cur = (cur & 0xFFFF000000000000UL)
                | ((ulong)(uint)id16 << 32)
                | (uint)ctx.Stamp2c;
            var rl = Levels[cl];
            int px = x >> (cl + 1), py = y >> (cl + 1);
            rl.Entries[py * rl.Width + px] = cur;
            ctx.BlockRecordAlloc?.Invoke(id16, cl + 1, x, y, (int)(cur >> 48 & 0xFF));
        }
        return ctx.BlockBase + (int)(cur >> 32 & 0xFFFF);
    }

    // FUN_6f10ed40 in its native coordinate domain: tier 0 indexes L0
    // directly; each higher tier shifts the same coordinates by its tier.
    // The existing ResolveCell accepts base-query-grid coordinates instead.
    public int ResolveNativeTier(int tier, int x, int y, out int outTier,
        PyramidCtx? ctx = null, int shift = 0)
    {
        ctx ??= Ctx;
        outTier = tier;
        if ((uint)tier >= LevelCount) return -1;
        var level = Levels[tier];
        int px = x >> tier, py = y >> tier;
        if ((uint)px >= (uint)level.Width || (uint)py >= (uint)level.Height) return -1;
        ulong entry = level.Entries[py * level.Width + px];
        int state = PyramidLevel.StateOf(entry, shift);
        if (state == 1) return -1;
        if (state == 2) return tier == 0 ? -1 : -2;
        int chosen = tier;
        for (int next = tier + 1; next < LevelCount; next++)
        {
            var upper = Levels[next];
            int ux = x >> next, uy = y >> next;
            if ((uint)ux >= (uint)upper.Width || (uint)uy >= (uint)upper.Height) break;
            ulong candidate = upper.Entries[uy * upper.Width + ux];
            if (PyramidLevel.StateOf(candidate, shift) != 0) break;
            entry = candidate;
            chosen = next;
        }
        outTier = chosen;
        if ((int)(entry & 0xFFFFFFFFu) != ctx.Stamp2c)
        {
            int id16 = (int)((uint)ctx.IdSource6c & 0xFFFFu);
            ctx.IdSource6c++;
            entry = (entry & 0xFFFF000000000000UL)
                | ((ulong)(uint)id16 << 32)
                | (uint)ctx.Stamp2c;
            var selected = Levels[chosen];
            int sx = x >> chosen, sy = y >> chosen;
            selected.Entries[sy * selected.Width + sx] = entry;
            ctx.BlockRecordAlloc?.Invoke(id16, chosen, x, y, (int)(entry >> 48 & 0xFF));
        }
        return ctx.BlockBase + (int)(entry >> 32 & 0xFFFF);
    }

    // spec §9.2 tierDesc 四档探针掩码（高字节 = 静态标志位视图）
    [StaticField]
    public static readonly uint[] TierDesc = { 0x06000006u, 0x80000080u, 0x40000040u, 0x04000004u };

    // FUN_6f109ab0 驱动：k=0 逐格探测（6f1096d0→6f109830）+ k≥1 2×2 聚合（6f109910）。
    // 重烘入口 = FUN_6f030ed0（全量 rect=NULL）；位图变化后统一重烘（§5.5）。
    // 重烘冲刷（幂等）：占位变更置脏 → 搜索入口（6f113380 对位）或泵首统一 Bake
    public void BakePendingFlush()
    {
        if (BakePending) { Bake(); BakePending = false; }
    }

    // FUN_6f109ab0(rect, mode): the entity's inline rectangle is row-first
    // (minY,minX,maxY,maxX) in world units relative to this pyramid's origin.
    // mode 1 clears only L0 channel byte +7; upper levels aggregate those
    // changed entries. mode 0 rebakes the same rectangle from BaseCells.
    public void UpdateWorldRectangle(int minY, int minX, int maxY, int maxX,
        bool clear, int baseCellWorldSize = 32)
    {
        if (baseCellWorldSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(baseCellWorldSize));
        minY = Math.Clamp(minY, 0, BaseHeight * baseCellWorldSize);
        minX = Math.Clamp(minX, 0, BaseWidth * baseCellWorldSize);
        maxY = Math.Clamp(maxY, 0, BaseHeight * baseCellWorldSize);
        maxX = Math.Clamp(maxX, 0, BaseWidth * baseCellWorldSize);
        if (minY >= maxY || minX >= maxX) return;
        for (int level = 0; level < LevelCount; level++)
        {
            var layer = Levels[level];
            int worldPerEntry = baseCellWorldSize << (level + 1);
            int top = Math.Clamp(minY / worldPerEntry, 0, layer.Height);
            int left = Math.Clamp(minX / worldPerEntry, 0, layer.Width);
            int bottom = Math.Clamp(maxY / worldPerEntry + 1, 0, layer.Height);
            int right = Math.Clamp(maxX / worldPerEntry + 1, 0, layer.Width);
            for (int y = top; y < bottom; y++)
            for (int x = left; x < right; x++)
            {
                if (level == 0)
                {
                    if (clear)
                        layer.Entries[y * layer.Width + x] &= ~0xFF00000000000000UL;
                    else BakeL0(x, y);
                }
                else BakeAggregate(level, x, y);
            }
        }
    }

    public void UpdateWorldRectangle(NativeWorldRectangle rectangle, bool clear,
        int baseCellWorldSize = 32)
    {
        if (rectangle.IsValid)
            UpdateWorldRectangle(rectangle.MinY, rectangle.MinX,
                rectangle.MaxY, rectangle.MaxX, clear, baseCellWorldSize);
    }

    public void Bake()
    {
        var l0 = Levels[0];
        for (int y = 0; y < l0.Height; y++)
            for (int x = 0; x < l0.Width; x++)
                BakeL0(x, y);
        for (int k = 1; k < LevelCount; k++)
        {
            var lk = Levels[k];
            for (int y = 0; y < lk.Height; y++)
                for (int x = 0; x < lk.Width; x++)
                    BakeAggregate(k, x, y);
        }
    }

    // 基础格探针（6f0f55f0）：静态高字节 + 软记录通道交集；非空链使用基础栅格访问戳去重。
    private bool ProbeBlocked(int x, int y, uint mask)
    {
        if (!InBase(x, y)) return true;
        uint cell = GetBaseCell(x, y);
        if ((cell & mask & 0xFF000000u) != 0) return true;
        uint id = cell & 0xFFFFFFu;
        if (id == 0xFFFFFFu) return false;
        int stamp = ++VisitStamp;
        for (int visited = 1; visited < 50 && id != 0xFFFFFFu; visited++)
        {
            if (id >= (uint)BaseRecords.Count) break;   // 低24位=0 的纯标志格：无链可走
            var slot = BaseRecords.Get((int)id);
            uint next = slot.Dword0 & 0xFFFFFFu;
            var rec = slot.Ptr;
            if (rec != null && (slot.Dword0 & 0xFF000000u) != 0x02000000u
                && rec.Stamp38 != -1 && (rec.Mask34 & 0x01000000u) != 0
                && (rec.State40 & 0x10000000u) != 0 && rec.Stamp38 != stamp)
            {
                rec.Stamp38 = stamp;
                if ((slot.Dword0 & 0xFF000000u) == 0x01000000u
                    && (rec.State40 & 0x8FFFFFFFu) == 0
                    && (rec.Mask34 & mask & 0x00FFFFFFu) != 0)
                    return true;
            }
            id = next;
        }
        return false;
    }

    public bool ProbeBasePassable(int x, int y, uint mask) => !ProbeBlocked(x, y, mask);

    // k=0：每通道独立探基础栅格 2×2 块（6f109830 ×4：描述子=四通道掩码、shift=0/2/4/6），
    // 被挡数 ==4 全挡 0b01 / 1-3 部分挡 0b10 / 0 不写
    private void BakeL0(int x, int y)
    {
        var lvl = Levels[0];
        int idx = y * lvl.Width + x;
        ulong e = lvl.Entries[idx] & ~0xFF00000000000000UL;   // 位域清写（BA 00 00 00 C0 D3 EA：清全部通道态）
        for (int c = 0; c < 4; c++)
        {
            int blocked = 0;
            for (int j = 0; j < 4; j++)
            {
                int bx = x * 2 + (j & 1), by = y * 2 + (j >> 1);
                if (ProbeBlocked(bx, by, TierDesc[c])) blocked++;
            }
            int sh = 62 - 2 * c;
            if (blocked == 4) e |= 1UL << sh;
            else if (blocked > 0) e |= 2UL << sh;
        }
        lvl.Entries[idx] = e;
    }

    // k≥1：每通道独立聚合 4 个子层目同通道 2bit —— 全挡/越界 → 计数+1；部分挡 → 立判部分挡；
    // 0 但 byte[rec+6]!=0（connector）→ 立判部分挡；计数==4 全挡 / 1-3 部分挡 / 0 不写
    private void BakeAggregate(int k, int x, int y)
    {
        var lk = Levels[k];
        var src = Levels[k - 1];
        int idx = y * lk.Width + x;
        ulong ne = lk.Entries[idx] & ~0xFF00000000000000UL;
        for (int c = 0; c < 4; c++)
        {
            int full = 0;
            bool partial = false;
            for (int j = 0; j < 4; j++)
            {
                int cx = x * 2 + (j & 1), cy = y * 2 + (j >> 1);
                if (cx >= src.Width || cy >= src.Height) { full++; continue; }
                ulong e = src.Entries[cy * src.Width + cx];
                int st = PyramidLevel.StateOf(e, 2 * c);
                if (st == 1) full++;
                else if (st == 2) partial = true;
                else if ((((uint)(e >> 48)) & 0xFF) != 0) partial = true;   // connector（byte+6）
            }
            int sh = 62 - 2 * c;
            if (!partial && full == 4) ne |= 1UL << sh;
            else if (partial || full > 0) ne |= 2UL << sh;
        }
        lk.Entries[idx] = ne;
    }
}

// CellRecordTable.Record +0x1c..+0x28: row-first integer world rectangle.
// FUN_6f0f9680 initializes all four fields to -1; FUN_6f0faed0 updates
// moving Presence records when their covered area changes.
public readonly struct NativeWorldRectangle
{
    public readonly int MinY;
    public readonly int MinX;
    public readonly int MaxY;
    public readonly int MaxX;

    public NativeWorldRectangle(int MinY, int MinX, int MaxY, int MaxX)
    {
        this.MinY = MinY;
        this.MinX = MinX;
        this.MaxY = MaxY;
        this.MaxX = MaxX;
    }

    [StaticField]
    public static NativeWorldRectangle Empty => new(-1, -1, -1, -1);
    public bool IsValid => MinY < MaxY && MinX < MaxX;

    public bool Equals(NativeWorldRectangle other) => MinY == other.MinY
        && MinX == other.MinX && MaxY == other.MaxY && MaxX == other.MaxX;

    public override bool Equals(object obj) => obj is NativeWorldRectangle other && Equals(other);

    public override int GetHashCode() => System.HashCode.Combine(MinY, MinX, MaxY, MaxX);

    public static bool operator ==(NativeWorldRectangle left, NativeWorldRectangle right) =>
        left.Equals(right);

    public static bool operator !=(NativeWorldRectangle left, NativeWorldRectangle right) =>
        !left.Equals(right);
}
// FA-B2.2 记录链槽表：槽 = {dword0=(type<<24)|next24, ptr}；0xffffff = 链尾。
[EnableClass]
public sealed class CellRecordTable
{

[EnableClass]

    public class Record                 // 派生：OccupancyRecord（占位登记）
    {
        public NativeWorldRectangle Bounds1c = NativeWorldRectangle.Empty;
        public uint Mask34;      // rec+0x34 阻挡掩码
        // +0x37 is the high byte of +0x34, not independent storage.
        public byte Visited37
        {
            get => (byte)(Mask34 >> 24);
            set => Mask34 = (Mask34 & 0x00FFFFFFu) | ((uint)value << 24);
        }
        public int Stamp38;      // rec+0x38 访问戳（-1=失效）
        public int RefCount3c;   // rec+0x3c 被基础格槽引用次数
        public uint State40;     // rec+0x40
        public int OwnerStamp = -1; // 占位登记属主簇戳（同簇豁免键；非占位记录 = -1）
        public object Owner;     // 占位登记属主（诊断/身份）（0x8fffffff / 0x60000000 两视图）
    }

    public struct Slot
    {
        public uint Dword0;      // (type<<24)|next24
        public Record Ptr;
    }

    private Slot[] _slots = new Slot[64];
    public int Count;

    public int Alloc(byte type, Record rec)
    {
        if (Count == _slots.Length) Array.Resize(ref _slots, Count * 2);
        _slots[Count] = new Slot { Dword0 = (uint)(type << 24) | 0xFFFFFFu, Ptr = rec };
        return Count++;
    }

    public ref Slot Get(int id) => ref _slots[id];
}
