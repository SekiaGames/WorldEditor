using System;
using System.Collections.Generic;
namespace ET.StandalonePathing.Core;


[ET.EnableClass]
public struct PyramidLevel
    {
    public int Width, Height;
    public ulong[] Entries;           // 8B/目（6f10ed40: base + (y*宽+x)*8）
    public CellRecordTable Records;
    public int VisitStamp;

    public static int StateOf(ulong entry, int shift) => (int)((entry >> (62 - shift)) & 3);
}



[ET.EnableClass]
[EnableMethod]
[ChildOf]
public sealed class PyramidCtx : Entity, IAwake
    {
    public int Stamp2c;
    public int IdSource6c;          // 块分配计数器（entry id16 = 低16位；native 16 位域同限）
    public int BlockBase;           // 块记录索引基址（实现格记录按格 id 索引，块记录 = BlockBase + id16）
    public PyramidCtxHooks Hooks;
}

public struct PyramidCtxHooks
{
    public Func<int, int, int, int, int, int>? BlockRecordAlloc;   // (id16, tier, x, y, connector字节)
}

[EntitySystemOf(typeof(PyramidCtx))]
public static partial class PyramidCtxSystem
{
    [EntitySystem]
    private static void Awake(this PyramidCtx self)
    {
    }
}
[EnableClass]
[EnableMethod]
[ChildOf]
public sealed class Pyramid : Entity, IAwake
{
    public const int LevelCount = 4;
    public readonly PyramidLevel[] Levels = new PyramidLevel[LevelCount];
    // Native CLrPathingAcc connection descriptors are shared by all fine requests.
    public readonly List<(int flag, int x, int y)> NativeConnections = new();

    // 基础查询栅格（与金字塔分离的承载者，§5.1/§5.2：L_k 格 = 基础格坐标 >> (k+1)，尺度 2/4/8/16）
    public int BaseWidth, BaseHeight;
    public uint[] BaseCells;
    public readonly CellRecordTable BaseRecords = new();   // 基础格记录链槽表
    public uint[] BaseDirtyWords = Array.Empty<uint>();
    public int BaseRecordCount;
    public uint BaseFreeHead = 0xFFFFFFu;
    public int VisitStamp;

    EntityRef<PyramidCtx> _ctxRef;
    public PyramidCtx Ctx
    {
        get
        {
            PyramidCtx ctx = _ctxRef.Entity;
            if (ctx == null)
            {
                ctx = AddChild<PyramidCtx>();
                _ctxRef = ctx;
            }
            return ctx;
        }
        set => _ctxRef = value;
    }     // 默认上下文（测试直驱；引擎传自有 ctx）
    public bool BakePending;           // 重烘脏标记（占位变更后延迟到泵首统一冲刷）

    public PyramidLevel Level(int l) => Levels[l];
    public bool InBase(int x, int y) => (uint)x < (uint)BaseWidth && (uint)y < (uint)BaseHeight;
    public uint GetBaseCell(int x, int y) => BaseCells[y * BaseWidth + x];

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

    public void InvalidateBaseRecord(CellRecordTable.Record record) => record.Stamp38 = -1;

    public void SweepAllBaseCells()
    {
        if ((uint)VisitStamp > 0x7FFFFFFFu) VisitStamp = 0;
        for (int index = 0; index < BaseWidth * BaseHeight; index++)
            SweepBaseCell(index % BaseWidth, index / BaseWidth);
    }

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

    public void FlushAllBaseDirtyWords()
    {
        if ((uint)VisitStamp > 0x7FFFFFFFu) VisitStamp = 0;
        for (int wordIndex = 0; wordIndex < BaseDirtyWords.Length; wordIndex++)
            if (BaseDirtyWords[wordIndex] != 0)
                FlushBaseDirtyWord(wordIndex);
    }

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

    public void StampConnectionWorldRect(float minX, float minY, float maxX, float maxY,
        float inverseLevelScale, byte index)
        => StampConnectionWorldRect(minX, minY, maxX, maxY, inverseLevelScale, index,
            int.MinValue, int.MinValue, int.MaxValue, int.MaxValue);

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

    public static Pyramid Create(ET.OpenWC3.War3SpatialMirrorState owner, int width, int height, uint[]? cells = null)
    {
        Pyramid py = owner.AddChild<Pyramid>();
        py.Initialize(width, height, cells);
        return py;
    }

    internal void Initialize(int width, int height, uint[]? cells)
    {
        BaseWidth = width;
        BaseHeight = height;
        BaseCells = Normalize(cells, width * height);
        BaseDirtyWords = new uint[((width * height) >> 5) + 1];
        int w = width, h = height;
        for (int k = 0; k < LevelCount; k++)
        {
            w = (w + 1) >> 1; h = (h + 1) >> 1;
            Levels[k] = new PyramidLevel { Width = w, Height = h, Entries = new ulong[w * h], Records = new CellRecordTable() };
        }
        Bake();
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
    public int ClimbCoarsest(int x, int y, int fallbackId, PyramidCtx? ctx = null, int shift = 0) =>
        PyramidTierSystem.ClimbCoarsest(this, x, y, fallbackId, ctx, shift);

    public int ResolveCell(int level, int x, int y, out int outLevel, PyramidCtx? ctx = null, int shift = 0) =>
        PyramidTierSystem.ResolveCell(this, level, x, y, out outLevel, ctx, shift);

    public int ResolveNativeTier(int tier, int x, int y, out int outTier,
        PyramidCtx? ctx = null, int shift = 0) =>
        PyramidTierSystem.ResolveNativeTier(this, tier, x, y, out outTier, ctx, shift);

    // spec §9.2 tierDesc 四档探针掩码（高字节 = 静态标志位视图）
    [StaticField]
    public static readonly uint[] TierDesc = { 0x06000006u, 0x80000080u, 0x40000040u, 0x04000004u };

    public void BakePendingFlush()
    {
        if (BakePending) { Bake(); BakePending = false; }
    }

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
    public bool ProbeBasePassable(int x, int y, uint mask) =>
        PyramidBakeSystem.ProbeBasePassable(this, x, y, mask);
    private void BakeL0(int x, int y) => PyramidBakeSystem.BakeL0(this, x, y);
    private void BakeAggregate(int k, int x, int y) => PyramidBakeSystem.BakeAggregate(this, k, x, y);

}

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
        public uint Mask34;
        public byte Visited37
        {
            get => (byte)(Mask34 >> 24);
            set => Mask34 = (Mask34 & 0x00FFFFFFu) | ((uint)value << 24);
        }
        public int Stamp38;
        public int RefCount3c;
        public uint State40;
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

[EntitySystemOf(typeof(Pyramid))]
public static partial class PyramidSystem
{
    [EntitySystem]
    private static void Awake(this Pyramid self)
    {
    }
}
