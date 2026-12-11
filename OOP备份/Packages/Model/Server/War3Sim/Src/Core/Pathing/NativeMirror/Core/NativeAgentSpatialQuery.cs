using System;
using System.Collections.Generic;
namespace ET.StandalonePathing.Core;

using Sim;

// AgileAgentQuery: 041940/041e30/041d60. This is the record query layer,
// not CUnit_Enum's ability predicates, owner resolution or target ranking.

[EnableClass]
public sealed class NativeAgentSpatialQuery
{
    public readonly Pyramid Grid;
    readonly List<Context> _contexts = new();
    int _depth;
[ET.EnableClass]

    sealed class Context
    {
        public readonly List<Entry> Entries = new(64);
        public bool Active;
    }

    // Native query vector entries are {record pointer, dword zero}, eight bytes each.
    public readonly struct Entry
    {
        public readonly CellRecordTable.Record Record;
        public readonly uint Extra;

        public Entry(CellRecordTable.Record Record, uint Extra)
        {
            this.Record = Record;
            this.Extra = Extra;
        }
    }

    public NativeAgentSpatialQuery(Pyramid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (grid.BaseWidth <= 0 || grid.BaseHeight <= 0
            || grid.BaseCells?.Length != checked(grid.BaseWidth * grid.BaseHeight))
            throw new ArgumentException("Expected an initialized native base grid", nameof(grid));
        Grid = grid;
    }

    public readonly struct Query : IDisposable
    {
        readonly NativeAgentSpatialQuery _owner;
        readonly int _depth;
        public IReadOnlyList<Entry> Entries => _owner._contexts[_depth].Entries;
        readonly Action<int> _release;
        internal Query(NativeAgentSpatialQuery owner, int depth, Action<int> release)
        { _owner = owner; _depth = depth; _release = release; }
        public void Dispose() => _release(_depth);
    }

    void Release(int depth)
    {
        if (_depth != depth + 1 || !_contexts[depth].Active)
            throw new InvalidOperationException("Native queries must be released once in nested order");
        _contexts[depth].Entries.Clear();
        _contexts[depth].Active = false;
        _depth--;
    }

    // Returns a snapshot in native row/column and newest-link-first order.
    // Nested callbacks may query again; their candidate vector uses another context.
    public Query Collect(NativeWorldRectangle bounds, uint rejectMask,
        CellRecordTable.Record boundRecord = null,
        Func<CellRecordTable.Record, bool> interference = null)
    {
        int depth = _depth++;
        if (depth == _contexts.Count) _contexts.Add(new Context());
        var context = _contexts[depth];
        context.Active = true;
        context.Entries.Clear();
        try
        {
            int y0 = Math.Max(0, bounds.MinY), x0 = Math.Max(0, bounds.MinX);
            int y1 = Math.Min(Grid.BaseHeight, bounds.MaxY), x1 = Math.Min(Grid.BaseWidth, bounds.MaxX);
            if (y0 < y1 && x0 < x1)
            {
                int batch = unchecked(++Grid.VisitStamp);
                // 041e30 query+20: a bound record is premarked, excluding self.
                if (boundRecord != null) boundRecord.Stamp38 = batch;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                        CollectCell(y * Grid.BaseWidth + x, batch, rejectMask, context.Entries, interference);
            }
            return new Query(this, depth, Release);
        }
        catch { Release(depth); throw; }
    }

    // 041940 selects the bound record's rectangle instead of query+24.
    public Query CollectBoundRecord(CellRecordTable.Record boundRecord, uint rejectMask)
        => Collect(boundRecord.Bounds1c, rejectMask, boundRecord);

    // 040d20 rectangle predicate after world-to-path projection. Presence bit
    // 0x01000000 is explicit input; callers must supply a proven mapping.
    public static bool InsideRectangle(WorldPt point,WorldPt min,WorldPt max,
        bool checkPresence=false,NativeWorldRectangle presence=default)
    {
        if(checkPresence)
        {
            // Native adds int32 bounds, then truncates division by two.
            int x=unchecked(presence.MinX+presence.MaxX)/2;
            int y=unchecked(presence.MinY+presence.MaxY)/2;
            if(!(x>FloorToInt(min.X)&&x<FloorToInt(max.X)
                &&y>FloorToInt(min.Y)&&y<FloorToInt(max.Y)))return false;
        }
        return point.X>min.X&&point.X<max.X&&point.Y>min.Y&&point.Y<max.Y;
    }

    // The geometric portion of 03f9c0/03ff30 versus 040200/0404a0.
    // Position lookup/owner-type validation belongs to the caller's agent service;
    // coordinates and radius here are already projected into the same native domain.
    public bool EnumerateCircle(WorldPt center, float radius, float scale, uint rejectMask,
        Func<CellRecordTable.Record, WorldPt> position,
        Func<CellRecordTable.Record, float> collisionRadius,
        Func<CellRecordTable.Record, bool> callback)
    {
        var bounds = ConvertBounds(CantPathSearchPoint.NativeAdd(center.Y, -radius),
            CantPathSearchPoint.NativeAdd(center.X, -radius),
            CantPathSearchPoint.NativeAdd(center.Y, radius),
            CantPathSearchPoint.NativeAdd(center.X, radius), scale);
        using var query = Collect(bounds, rejectMask);
        var entries = query.Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            float targetRadius = collisionRadius == null ? 0f : collisionRadius(entry.Record);
            if (InsideCircle(center, position(entry.Record), radius, targetRadius)
                && !callback(entry.Record)) return false; // zero stops native enumeration
        }
        return true;
    }

    public static bool InsideCircle(WorldPt center, WorldPt target, float radius, float targetRadius)
    {
        float distance = DistanceSquared(center, target);
        float reach = CantPathSearchPoint.NativeAdd(radius, targetRadius);
        return distance <= CantPathSearchPoint.NativeMultiply(reach, reach);
    }

    public static float DistanceSquared(WorldPt center, WorldPt target)
    {
        float dx = CantPathSearchPoint.NativeAdd(-center.X, target.X);
        float dy = CantPathSearchPoint.NativeAdd(-center.Y, target.Y);
        return CantPathSearchPoint.NativeAdd(CantPathSearchPoint.NativeMultiply(dx, dx),
            CantPathSearchPoint.NativeMultiply(dy, dy));
    }

    // B-family 10c1d0/10c100 shares cell chains but uses 10b210 admission.
    public Query CollectInterference(NativeWorldRectangle bounds,
        Func<CellRecordTable.Record, bool> accept) => Collect(bounds, 0, null, accept);

    void CollectCell(int cell, int batch, uint rejectMask, List<Entry> entries,
        Func<CellRecordTable.Record, bool> interference)
    {
        uint id = Grid.BaseCells[cell] & 0xffffffu;
        if (id == 0xffffffu) return;
        int cellStamp = unchecked(++Grid.VisitStamp);
        while (id != 0xffffffu)
        {
            var slot = Grid.BaseRecords.Get((int)id);
            id = slot.Dword0 & 0xffffffu;
            uint kind = slot.Dword0 & 0xff000000u;
            if (kind == 0x02000000u) continue;
            var record = slot.Ptr;
            int stamp = record.Stamp38;
            if (stamp == batch || stamp == cellStamp || stamp == -1) continue;
            if (kind == 0x01000000u)
            {
                // 041a60 consumes byte +3f, the high byte of packed dword +3c.
                // Do not replace this expression with pathing's Mask34 intersection.
                uint reject = QueryMask(record) & rejectMask
                    | (record.State40 >> 28 & 1u);
                if (interference != null ? interference(record) : reject == 0)
                    entries.Add(new Entry(record, 0));
                record.Stamp38 = batch; // rejected objects are marked too
            }
            else record.Stamp38 = cellStamp; // tombstone masks older live links in this cell
        }
    }

    public static uint QueryMask(CellRecordTable.Record record)
    {
        byte packed = (byte)((uint)record.RefCount3c >> 24);
        uint category = 0x10000u << (packed >> 4 & 7);
        return ((category >> 17 & 1u) << (packed & 15))
            | ((2u - (record.Mask34 >> 26 & 1u)) * 0x10000000u)
            | ((2u - (record.Mask34 >> 25 & 1u)) * 0x04000000u)
            | ((2u - (uint)(packed >> 7)) * 0x01000000u)
            | category;
    }

    // 041860 -> 041c60: multiply rectangle sides using native soft arithmetic,
    // floor each side, then add one to the two high bounds. Inputs are already
    // relative to the native map origin; scale is descriptor/grid +68.
    public static NativeWorldRectangle ConvertBounds(float minY, float minX,
        float maxY, float maxX, float scale)
        => new(FloorToInt(CantPathSearchPoint.NativeMultiply(minY, scale)),
            FloorToInt(CantPathSearchPoint.NativeMultiply(minX, scale)),
            unchecked(FloorToInt(CantPathSearchPoint.NativeMultiply(maxY, scale)) + 1),
            unchecked(FloorToInt(CantPathSearchPoint.NativeMultiply(maxX, scale)) + 1));

    // Exact 053a90 -> 052f30 bit operations, including negative coordinates.
    public static int FloorToInt(float value)
    {
        uint bits = BitConverter.SingleToUInt32Bits(value);
        int exponent = (int)(bits >> 23 & 255) - 127;
        if (exponent < 0)
            bits = (bits & 0x80000000u) != 0 && (bits << 1) != 0 ? 0xbf800000u : 0u;
        else if (exponent < 23)
        {
            uint mask = unchecked((uint)(int.MinValue >> ((exponent + 8) & 31)));
            if ((bits & 0x80000000u) == 0) bits &= mask;
            else
            {
                uint fraction = unchecked((bits & 0x7fffffu) + ~mask) & mask;
                bits = ((fraction >> 23) + 127u + (uint)exponent) * 0x800000u
                    | (fraction & 0x7fffffu) | 0x80000000u;
            }
        }
        uint e = bits >> 23 & 255;
        if (e < 127) return 0;
        uint mantissa = bits & 0x7fffffu | 0x800000u;
        int shift = 150 - (int)e;
        uint integral = shift >= 0 ? mantissa >> (shift & 31) : mantissa << (-shift & 31);
        uint sign = unchecked((uint)((int)bits >> 31));
        return unchecked((int)((sign ^ integral) - sign));
    }

    // 0faed0 / 1b6dd0: preserve intersection links and append lazy exits/entries.
    // Rectangle differences are emitted in native order, then applied backwards.
    public void Relocate(CellRecordTable.Record record, NativeWorldRectangle next)
    {
        var old = record.Bounds1c;
        if (old == next) return;
        Span<NativeWorldRectangle> pieces = stackalloc NativeWorldRectangle[4];
        int count = Difference(old, next, pieces);
        for (int i = count - 1; i >= 0; i--) InsertRectangle(record, pieces[i], 0);
        count = Difference(next, old, pieces);
        for (int i = count - 1; i >= 0; i--) InsertRectangle(record, pieces[i], 1);
        record.Bounds1c = next;
    }

    void InsertRectangle(CellRecordTable.Record record, NativeWorldRectangle bounds, byte kind)
    {
        int y0 = Math.Max(0, bounds.MinY), x0 = Math.Max(0, bounds.MinX);
        int y1 = Math.Min(Grid.BaseHeight, bounds.MaxY), x1 = Math.Min(Grid.BaseWidth, bounds.MaxX);
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++) Grid.InsertBaseRecord(x, y, record, kind);
    }

    public static int Difference(NativeWorldRectangle a, NativeWorldRectangle b,
        Span<NativeWorldRectangle> output)
    {
        if (!a.IsValid) return 0;
        if (!b.IsValid || a.MinY >= b.MaxY || b.MinY >= a.MaxY
            || a.MinX >= b.MaxX || b.MinX >= a.MaxX)
        { output[0] = a; return 1; }
        int count = 0, low = a.MinY, high = a.MaxY;
        if (a.MinY < b.MinY)
        { output[count++] = new(a.MinY, a.MinX, b.MinY, a.MaxX); low = b.MinY; }
        if (b.MaxY < a.MaxY)
        { output[count++] = new(b.MaxY, a.MinX, a.MaxY, a.MaxX); high = b.MaxY; }
        if (a.MinX < b.MinX) output[count++] = new(low, a.MinX, high, b.MinX);
        if (b.MaxX < a.MaxX) output[count++] = new(low, b.MaxX, high, a.MaxX);
        return count;
    }
}
