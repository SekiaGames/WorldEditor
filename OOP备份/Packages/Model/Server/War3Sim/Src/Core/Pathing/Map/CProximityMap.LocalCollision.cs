﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Pathing;


public sealed partial class CProximityMap
{
    public bool LocalCollisionEnabled { get; set; } =
        Environment.GetEnvironmentVariable("OPENWC3_LOCAL_COLLISION") != "0";
    public long LocalCollisionBlockedCount { get; internal set; }
    readonly Stack<List<UnitLegacy>> _localCollisionLists = new();
    internal List<UnitLegacy> RentLocalCollisionList() => _localCollisionLists.Count > 0
        ? _localCollisionLists.Pop() : new List<UnitLegacy>();
    internal void ReturnLocalCollisionList(List<UnitLegacy> result)
    {
        result.Clear();
        if (_localCollisionLists.Count < 64) _localCollisionLists.Push(result);
    }

    // EP79: 112890 clamps the look-ahead vector to one pathing cell, then
    // dispatches 5cc0/5f20/6260/65c0. This collector deliberately does NOT use
    // UnitBlocksPathing: moving and request-filtered presences still participate.
    internal void CollectLocalCollision(UnitLegacy self, Vec2 from, Vec2 toward,
        List<UnitLegacy> result)
    {
        Vec2 delta = toward - from;
        float length = delta.Length;
        Vec2 probe = length > CellSize ? from + delta * (CellSize / length) : toward;
        int x = CellX(probe.X), y = CellY(probe.Y);
        int direction = (x > CellX(from.X) ? 2 : x < CellX(from.X) ? 8 : 0)
            | (y > CellY(from.Y) ? 4 : y < CellY(from.Y) ? 1 : 0);
        CollectLocalCollisionCells(self, x, y, direction, result);
    }

    internal void CollectLocalCollisionCells(UnitLegacy self, int x, int y,
        int direction, List<UnitLegacy> result)
    {
        result.Clear();
        if (self == null || !self.PathingEnabled || self.IsBuilding) return;
        uint channel = self.PathingQueryMask;
        bool ghost = self.State.Is(StateModType.DisableUnitCollision);
        void Cell(int cx, int cy)
        {
            if (result.Count >= 32) return;
            if (!IsStaticPathable(cx, cy, self.MovementType,self))
            {
                result.Add(null); // Native null entry denotes terrain/out-of-bounds.
                return;
            }
            if (ghost) return;
            int node = Cells[IndexOf(cx, cy)].ChainHead;
            while (node != -1 && result.Count < 32)
            {
                var n = _nodes[node];
                UnitLegacy other = n.UnitLegacy;
                if (other != self && other is { Alive: true, Removed: false, PathingEnabled: true }
                    && (n.PresenceMask & channel) != 0
                    && NativePresenceCoversCell(other, cx, cy)
                    && !other.State.Is(StateModType.DisableUnitCollision))
                    result.Add(other);
                node = n.Next;
            }
        }
        void H(int cx, int cy, int count)
        { for (int i = 0; i < count; i++) Cell(cx + i, cy); }
        void V(int cx, int cy, int count)
        { for (int i = 0; i < count; i++) Cell(cx, cy + i); }
        int tier = Footprint.FpLevel(self.CollisionSize);
        if (tier == 0)
        {
            Cell(x, y);
            switch (direction)
            {
                case 3: Cell(x-1,y); Cell(x,y+1); break;
                case 6: Cell(x-1,y); Cell(x,y-1); break;
                case 9: Cell(x+1,y); Cell(x,y+1); break;
                case 12: Cell(x+1,y); Cell(x,y-1); break;
            }
            return;
        }
        int nCells = tier + 1;
        int lo = tier == 3 ? -2 : -1;
        int hi = tier == 1 ? 0 : 1;
        switch (direction)
        {
            case 1: H(x+lo,y+lo,nCells); break;
            case 2: V(x+hi,y+lo,nCells); break;
            case 3: H(x+lo-1,y+lo,nCells+1); V(x+hi,y+lo+1,nCells); break;
            case 4: H(x+lo,y+hi,nCells); break;
            case 6: H(x+lo-1,y+hi,nCells+1); V(x+hi,y+lo-1,nCells); break;
            case 8: V(x+lo,y+lo,nCells); break;
            case 9: H(x+lo,y+lo,nCells+1); V(x+lo,y+lo+1,nCells); break;
            case 12: H(x+lo,y+hi,nCells+1); V(x+lo,y+lo-1,nCells); break;
            default:
                for (int row = 0; row < nCells; row++) H(x+lo,y+lo+row,nCells);
                break;
        }
    }

    // 10cce0's Presence rectangle and the local collector use the same tier
    // shape around floor(pos): [0,0], [-1,0], [-1,1], [-2,1]. Retain this
    // per-entry check so a stale registration cannot enlarge local collision.
    bool NativePresenceCoversCell(UnitLegacy unit, int x, int y)
    {
        int tier = Footprint.FpLevel(unit.CollisionSize);
        int lo = tier == 0 ? 0 : tier == 3 ? -2 : -1;
        int hi = tier < 2 ? 0 : 1;
        int ux = CellX(unit.Pos.X), uy = CellY(unit.Pos.Y);
        return x >= ux + lo && x <= ux + hi && y >= uy + lo && y <= uy + hi;
    }
}
