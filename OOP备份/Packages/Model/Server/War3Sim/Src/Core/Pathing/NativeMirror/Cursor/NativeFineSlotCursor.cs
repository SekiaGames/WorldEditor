using System;
namespace ET.StandalonePathing.Cursor;

using Core;
using System.Collections.Generic;

// CLrPath+0x60/+0x70/+0x78 的槽级消费核。
// 调用方负责 115650 的位置提交及连接表查询；本类只复现 112780/112460/114230 的分支。




[ET.EnableClass]
public sealed class NativeFineSlotCursor
    {
    public readonly IReadOnlyList<WorldPt> Slots;
    public int Cursor;

    public NativeFineSlotCursor(IReadOnlyList<WorldPt> slots, int cursor)
    {
        Slots = slots;
        Cursor = cursor;
    }

    // FUN_6f114fc0(level=1), called by 113380 immediately after 10f400:
    // Route+0x78 = Route+0x70 - 1. An empty result leaves the -1 sentinel.
    public void InstallSearchResult() => Cursor = Slots.Count - 1;

    // FUN_6f112780：前一槽 x 与零有序相等，y 向零截断后取 AL。
    public byte ConnectorBefore()
    {
        if (Cursor < 2) return 0;
        if (Cursor > Slots.Count) throw new ArgumentOutOfRangeException(nameof(Cursor));
        var slot = Slots[Cursor - 1];
        return slot.X == 0f ? unchecked((byte)(int)slot.Y) : (byte)0;
    }

    // FUN_6f114230：从 cursor-1 往前累计相邻槽段长；特殊槽或累计 ≥10 即停。
    // markerMode 对应原版第三实参：0 返回特殊槽后一个索引，非零返回前一个索引。
    public int Reposition(bool markerMode, out bool hitMarker)
    {
        hitMarker = false;
        if (Cursor == 0) return 0;
        if (Cursor < 0 || Cursor >= Slots.Count) throw new ArgumentOutOfRangeException(nameof(Cursor));
        int i = Cursor - 1;
        if (i == 0) return 0;
        float length = 0f;
        while (i > 0)
        {
            var here = Slots[i];
            // UCOMISS + LAHF / TEST AH,0x44 / JNP: only ordered equality
            // yields odd parity after TEST and enters the marker branch.
            if (here.X == 0f)
            {
                hitMarker = true;
                return markerMode ? i - 1 : i + 1;
            }
            var next = Slots[i + 1];
            float dx = next.X - here.X, dy = next.Y - here.Y;
            length += MathF.Sqrt(dx * dx + dy * dy);
            if (length >= 10f) return i;
            i--;
        }
        return 0;
    }

    // FUN_6f112580: first scan stops before a marker; if one was seen, scan again
    // from that returned cursor with markerMode=0. Both writes target Route+0x78.
    public void ResetFrontier()
    {
        Cursor = Reposition(true, out bool hitMarker);
        if (hitMarker) Cursor = Reposition(false, out _);
    }

    // FUN_6f1144c0(selector=0): active slot is scaled by the Route system's
    // cell-to-world factor. Exhausted/invalid slot cursors publish Route+0x1c.
    public WorldPt SelectMoveTarget(WorldPt fallback, float cellToWorld)
    {
        if (Cursor == 0 || (uint)Cursor >= (uint)Slots.Count) return fallback;
        var slot = Slots[Cursor];
        return new WorldPt(slot.X * cellToWorld, slot.Y * cellToWorld);
    }

    // FUN_6f112460：connectorEnabled = 111950(table[id].flag & 1)，
    // tryConnector = 115650(槽[cursor-2] × Route系统 scale64)。失败保留游标。
    public bool Consume(bool allowConnector, float cellToWorld, Func<byte, bool> connectorEnabled,
        Func<WorldPt, bool> tryConnector, out bool connectorUsed)
    {
        connectorUsed = false;
        if (Cursor == 0) return true;
        if (allowConnector)
        {
            byte id = ConnectorBefore();
            if (id != 0)
            {
                if (!connectorEnabled(id)) Cursor -= 2;
                else
                {
                    if (Cursor < 2) return false;
                    var cell = Slots[Cursor - 2];
                    if (!tryConnector(new WorldPt(cell.X * cellToWorld,
                                                  cell.Y * cellToWorld))) return false;
                    connectorUsed = true;
                    Cursor -= 2;
                }
            }
        }
        Cursor = Reposition(false, out _);
        return true;
    }

    // FUN_6f112660: a far (or unordered) active slot returns 0 without changing
    // the cursor. A near slot calls 112460(1); failure latches +0x94 to at least
    // 20 and returns 2. Success invalidates coarse +0x74, returning 1 only if
    // 115650 submitted a connector landing, otherwise 0.
    public int Step(WorldPt positionCell, bool forceConsume, float cellToWorld,
        Func<byte, bool> connectorEnabled, Func<WorldPt, bool> tryConnector,
        ref int waitCounter, ref int coarseCursor)
    {
        if (Cursor == 0) return 0;
        if (Cursor < 0 || Cursor >= Slots.Count) throw new ArgumentOutOfRangeException(nameof(Cursor));
        if (!forceConsume)
        {
            var slot = Slots[Cursor];
            float dx = slot.X - positionCell.X;
            float dy = slot.Y - positionCell.Y;
            float distanceSq = dx * dx + dy * dy;
            float radiusSq = NativeConstants.NearThresholdSq;
            // COMISS(radiusSq, distanceSq) + JC: unordered also takes the far branch.
            if (!(distanceSq <= radiusSq)) return 0;
        }
        if (!Consume(true, cellToWorld, connectorEnabled, tryConnector, out bool connectorUsed))
        {
            if (waitCounter < NativeConstants.BackoffTicks) waitCounter = NativeConstants.BackoffTicks;
            return 2;
        }
        coarseCursor = -1;
        return connectorUsed ? 1 : 0;
    }
}
