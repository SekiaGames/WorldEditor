﻿using System;
using System.Linq;
using ET.StandalonePathing.Core;

namespace ET.OpenWC3.Pathing;


public sealed partial class CProximityMap
{
    // 03bad0 -> 1126f0 -> 0f4ef0 -> 0f4fb0 is an identity query.
    // Unlike 0f5100, it skips unrelated records and never tests terrain masks
    // or collision-exemption bits. Registered overlays insert kind 0 then 1;
    // the kind 1 head is the first matching record for that owner.
    internal bool HarvestTargetRecordInRing(int cx,int cy,int ring,int span,
        CPathingFootprint footprint,UnitLegacy target,int overlayHandle=0)
    {
        int left=cx-ring,top=cy-ring,right=left+span-1,bottom=top+span-1;
        bool Match(int x,int y)
        {
            if(!InBounds(x,y))return false;
            if(overlayHandle!=0)
                return _terrain.TryGetUnwalkableOverlayOrder(x,y,out var records)
                    &&records.Contains(overlayHandle);
            if(footprint!=null)
                return footprint.OverlayHandle!=0
                    &&footprint.HasUnwalkableRecord(this,x,y)
                    &&_terrain.TryGetUnwalkableOverlayOrder(x,y,out var handles)
                    &&handles.Contains(footprint.OverlayHandle);
            if(target==null||!target.Alive||!target.PathingEnabled)return false;
            for(int id=Cells[IndexOf(x,y)].ChainHead;id!=-1;id=_nodes[id].Next)
                if(ReferenceEquals(_nodes[id].UnitLegacy,target))return true;
            return false;
        }
        for(int x=left;x<=right;x++)if(Match(x,top))return true;
        for(int y=top+1;y<=bottom;y++)if(Match(right,y))return true;
        for(int x=right-1;x>=left;x--)if(Match(x,bottom))return true;
        for(int y=bottom-1;y>top;y--)if(Match(left,y))return true;
        return false;
    }




    // Evaluate the same 0f5100 kind-1 records directly. The reference below
    // used to allocate a complete one-cell Pyramid for each grid query.
    internal bool TryProbeNativePresenceCell(int cx, int cy, MovementType movement,
        UnitLegacy self, UnitLegacy focus, bool inclusive, out NativeCellQueryResult result)
    {
        bool available = ProbePresenceChain(cx,cy,movement,self,focus,inclusive,out result);
        return available;
    }

    bool ProbePresenceChain(int cx,int cy,MovementType movement,UnitLegacy self,UnitLegacy focus,
        bool inclusive,out NativeCellQueryResult result)
    {
        result = default;
        if (!InBounds(cx,cy) || _terrain.HasPathingOverlayAt(cx,cy)
            || !IsBasePathable(cx,cy,movement,self)) return false;
        int head = Cells[IndexOf(cx,cy)].ChainHead;
        if (head == -1) return true;
        // The reference validates the entire snapshot before probing it.
        for (int id=head;id!=-1;id=_nodes[id].Next)
        {
            UnitLegacy unit = _nodes[id].UnitLegacy;
            if (unit is { Alive:true, PathingEnabled:true }
                && unit.State.Is(StateModType.DisableUnitCollision)) return false;
        }
        uint query = QueryMaskOf(movement,self) & 0x00ffffffu;
        bool hit = false;
        for (int id=head;id!=-1;id=_nodes[id].Next)
        {
            PresenceNode node = _nodes[id];
            UnitLegacy unit = node.UnitLegacy;
            if (unit == null || !unit.Alive || !unit.PathingEnabled) continue;
            bool matches = ReferenceEquals(unit,focus);
            hit |= matches;
            if (!ReferenceEquals(unit,self) && !matches
                && (inclusive || !unit.MovingPresenceFilteredForPlanning)
                && (node.PresenceMask & query) != 0)
            { result = new(true,hit);  return true; }
        }
        result = new(false,hit);
        
        return true;
    }

    // Snapshot one existing Presence chain for the standalone native query.
    // A covered cell is handled by the separate ordered PathTex bridge.

    // Replay the original kind 0 then kind 1 callback for each overlay owner
    // in insertion order. Head insertion makes the newest owner visible first.
    internal bool TryProbeNativePathTexCell(int cx, int cy, MovementType movement,
        UnitLegacy self, int focusOverlayHandle, out NativeCellQueryResult result)
        => TryProbeNativePathTexCell(cx,cy,movement,self,focusOverlayHandle,
            null,out result);

    internal bool TryProbeNativePathTexCell(int cx, int cy, MovementType movement,
        UnitLegacy self, int focusOverlayHandle, UnitLegacy focusUnit,
        out NativeCellQueryResult result, bool inclusive = false, bool targetIdentityOnly = false)
    {
        bool available = ProbeOrderedCell(cx,cy,movement,self,focusOverlayHandle,focusUnit,out result,inclusive,targetIdentityOnly);
        return available;
    }

    bool ProbeOrderedCell(int cx,int cy,MovementType movement,UnitLegacy self,
        int focusOverlayHandle,UnitLegacy focusUnit,out NativeCellQueryResult result,bool inclusive,
        bool targetIdentityOnly)
    {
        result = default;
        // Non-foot target contact consumes HitFocus independently of Blocked.
        // Ordinary obstruction still includes the other PathTex pixel channels
        // through the terrain adapter; this red-record bridge does not replace it.
        // Adapter availability is independent of terrain. An absent red overlay
        // falls through to Presence, which performs the one base-terrain check.
        if ((!targetIdentityOnly && movement != MovementType.Foot) || !InBounds(cx,cy)
            || !_terrain.TryGetUnwalkableOverlayOrder(cx,cy,out var handles)
            || !IsBasePathable(cx,cy,movement,self)) return false;
        // Overlay handles are appended in ascending insertion sequence; the
        // Presence head chain is descending (0faed0 retains intersection nodes).
        // Merge those streams in native head order instead of collecting/sorting.
        // Validate the whole input first, preserving the fallback contract even
        // if an earlier record would block before an unsupported record.
        long overlaySequence=0;
        for (int index=0;index<handles.Count;index++)
        {
            int handle=handles[index];
            if (!_terrain.TryGetOverlayRecordSequence(handle,out overlaySequence)) return false;
        }
        for (int id=Cells[IndexOf(cx,cy)].ChainHead;id!=-1;id=_nodes[id].Next)
        {
            PresenceNode node = _nodes[id];
            if (node.UnitLegacy?.State.Is(StateModType.DisableUnitCollision) == true) return false;
        }
        uint query = QueryMaskOf(movement,self) & 0x00ffffffu;
        bool hit = false;
        // Insertion puts each record at the head. kind 1 precedes kind 0
        // for an overlay; the shared visit stamp suppresses the latter.
        int overlayIndex=handles.Count-1;
        int presence=Cells[IndexOf(cx,cy)].ChainHead;
        // Validation already read the newest overlay's sequence. No records
        // mutate between validation and this merge, so retain that lookup.
        while(overlayIndex>=0||presence!=-1)
        {
            if(overlayIndex>=0&&(presence==-1||overlaySequence>_nodes[presence].RecordSequence))
            {
                hit |= handles[overlayIndex] == focusOverlayHandle;
                if ((query & 2u) != 0)
                { result = new(true,hit);  return true; }
                if(--overlayIndex>=0)_terrain.TryGetOverlayRecordSequence(handles[overlayIndex],out overlaySequence);
            }
            else
            {
                PresenceNode node=_nodes[presence];
                presence=node.Next;
                UnitLegacy unit = node.UnitLegacy;
                if (unit == null || !unit.Alive || !unit.PathingEnabled) continue;
                bool matches = ReferenceEquals(unit,focusUnit);
                hit |= matches;
                if (!ReferenceEquals(unit,self) && !matches
                    && (inclusive || !unit.MovingPresenceFilteredForPlanning)
                    && (node.PresenceMask & query) != 0)
                { result = new(true,hit);  return true; }
            }
        }
        result = new(false,hit);
        
        return true;
    }


}
