using System;
namespace ET.StandalonePathing.Cursor;

using Core;
using System.Collections.Generic;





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

    public void InstallSearchResult() => Cursor = Slots.Count - 1;

    public byte ConnectorBefore()
    {
        if (Cursor < 2) return 0;
        if (Cursor > Slots.Count) throw new ArgumentOutOfRangeException(nameof(Cursor));
        var slot = Slots[Cursor - 1];
        return slot.X == 0f ? unchecked((byte)(int)slot.Y) : (byte)0;
    }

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

    public void ResetFrontier()
    {
        Cursor = Reposition(true, out bool hitMarker);
        if (hitMarker) Cursor = Reposition(false, out _);
    }

    public WorldPt SelectMoveTarget(WorldPt fallback, float cellToWorld)
    {
        if (Cursor == 0 || (uint)Cursor >= (uint)Slots.Count) return fallback;
        var slot = Slots[Cursor];
        return new WorldPt(slot.X * cellToWorld, slot.Y * cellToWorld);
    }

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
