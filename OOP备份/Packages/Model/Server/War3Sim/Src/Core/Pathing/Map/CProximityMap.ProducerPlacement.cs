﻿using System;
using ET.StandalonePathing.Core;
using ET.StandalonePathing.Placement;
using ET.StandalonePathing.Sim;
using ET.StandalonePathing.Execution;

namespace ET.OpenWC3.Pathing;


public sealed partial class CProximityMap
{
    // CreateUnit's building branch: 635de0 -> 661d60 -> 633ec0.
    // The simulation supplies 651920's type/PathTex placement predicate;
    // the ring order, terrain gate and outer 211780 projection stay here.
    internal Vec2 ResolveCreatedBuildingPlacement(UnitLegacy building,
        Func<Vec2,bool> acceptsProjectedPoint,out bool found)
    {
        var desired=new WorldPt(building.Pos.X,building.Pos.Y);
        var min=new WorldPt(_terrain.OriginX,_terrain.OriginY);
        var max=new WorldPt(min.X+Width*32f,min.Y+Height*32f);
        var texture=building.PathingTexture;
        if(texture==null){found=false;return building.Pos;}
        int mode=CantPathRelationArea.ModeFromRawDegrees(building.Facing*180f/MathF.PI);
        var extent=new CantPathRelationExtent(texture.Width,texture.Height);
        WorldPt Project(WorldPt point)=>CantPathRelationProjection.Project(
            point,extent,mode,min,max,32,16);
        var frame=NativePlacementSearchInput.Prepare(desired,
            desired.Y,desired.X,desired.Y,desired.X,min,max,32,
            building.CollisionSize,building.PathingQueryMask);
        var query=new PlacementQuery {Pyramid=Pyramid.Create(1,1),
            CellQuery=(x,y,mask,strict)=>PlacementCell(building,x,y,mask,strict)};
        int level=_terrain.GetPlacementLevel(CellX(desired.X),CellY(desired.Y));
        found=frame.TrySearchSpecialTerrain(query,desired,min,0,building.PlayerId,
            (_,point,__)=>{var projected=Project(point);
                return !acceptsProjectedPoint(new Vec2(projected.X,projected.Y));},
            c=>_terrain.GetPlacementLevel(c.X,c.Y),level,out var result);
        // 635de0 applies the relation projection even if its inner 633ec0
        // search failed (633ec0 itself projects only on success).
        result=Project(result);
        return new Vec2(result.X,result.Y);
    }

    // 3e4a20 -> 650cb0, ordinary ground hero (66ea60=0; no PathTex).
    // The hero is still dead/detached during both searches. Only the later
    // revive state restoration registers it at the committed position.
    internal Vec2 ResolveAltarRevive(UnitLegacy hero, UnitLegacy altar, out bool producerFound,
        out bool correctionFound)
        => ResolveProducerExit(hero, altar, true, out producerFound, out correctionFound);

    // 549670 uses the stored worker itself as ECX and its rawcode as EDX.
    // Its current position is the structure centre, and rally is explicitly null.
    internal Vec2 ResolveStoredWorkerExit(UnitLegacy worker, out bool producerFound,
        out bool correctionFound)
        => ResolveProducerExit(worker, worker, false, out producerFound, out correctionFound);

    // Human build +340 (526920) submits the worker's existing position with
    // correction enabled. Unlike stored-worker release, there is no producer
    // exit search and no building-centre/radius stand point.
    internal Vec2 ResolveHumanConstructionPosition(UnitLegacy worker, out bool found)
    {
        var desired = new WorldPt(worker.Pos.X, worker.Pos.Y);
        var min = new WorldPt(_terrain.OriginX, _terrain.OriginY);
        var max = new WorldPt(min.X + Width * 32f, min.Y + Height * 32f);
        var frame = NativePlacementSearchInput.Prepare(desired,
            desired.Y, desired.X, desired.Y, desired.X, min, max, 32,
            worker.CollisionSize, worker.PathingQueryMask);
        var query = new PlacementQuery { Pyramid = Pyramid.Create(1, 1),
            CellQuery = (x, y, mask, strict) => PlacementCell(worker, x, y, mask, strict) };
        int level = _terrain.GetPlacementLevel(CellX(desired.X), CellY(desired.Y));
        found = frame.TrySearchDefaultTerrain(query, desired, min,
            c => _terrain.GetPlacementLevel(c.X, c.Y), level, out var resolved);
        return new Vec2(resolved.X, resolved.Y);
    }

    // Point placement shares 03baf0's clamping, 636930 terrain layer gate,
    // and the live native footprint/Presence queries used by producer exits.
    public bool TryResolveSpawnPlacement(UnitLegacy unit, Vec2 desired, out Vec2 position)
    {
        var point = new WorldPt(desired.X, desired.Y);
        var min = new WorldPt(_terrain.OriginX, _terrain.OriginY);
        var max = new WorldPt(min.X + Width * 32f, min.Y + Height * 32f);
        var frame = NativePlacementSearchInput.Prepare(point,
            point.Y, point.X, point.Y, point.X, min, max, 32,
            unit.CollisionSize, unit.PathingQueryMask);
        var query = new PlacementQuery { Pyramid = Pyramid.Create(1, 1),
            CellQuery = (x, y, mask, strict) => PlacementCell(unit, x, y, mask, strict) };
        int level = _terrain.GetPlacementLevel(CellX(desired.X), CellY(desired.Y));
        bool found = frame.TrySearchDefaultTerrain(query, point, min,
            c => _terrain.GetPlacementLevel(c.X, c.Y), level, out var resolved);
        position = new Vec2(resolved.X, resolved.Y);
        return found;
    }

    // Factory d01c3 uses the producer search result as admission. Unlike
    // altar revival, a failure must not run a second position correction.
    public bool TryResolveProducedUnitPlacement(UnitLegacy unit,UnitLegacy producer,out Vec2 position)
    {
        position=ResolveProducerExit(unit,producer,true,out bool found,out _,allowCorrection:false);
        return found;
    }

    Vec2 ResolveProducerExit(UnitLegacy hero, UnitLegacy altar, bool useRally,
        out bool producerFound, out bool correctionFound,bool allowCorrection=true)
    {
        var desired = new WorldPt(altar.Pos.X, altar.Pos.Y);
        var min = new WorldPt(_terrain.OriginX, _terrain.OriginY);
        var max = new WorldPt(min.X + Width * 32f, min.Y + Height * 32f);
        var texture = altar.PathingTexture;
        float degrees = CantPathSearchPoint.NativeMultiply(
            altar.Transform.NativeFacing8c, 57.295780181884766f);
        int variant = 2;
        if (useRally && altar.RallyPoint is Vec2 rally)
        {
            float dx = CantPathSearchPoint.NativeAdd(rally.X, -desired.X);
            float dy = CantPathSearchPoint.NativeAdd(rally.Y, -desired.Y);
            float length = CantPathSearchPoint.NativeSqrt(
                CantPathSearchPoint.NativeAdd(
                    CantPathSearchPoint.NativeMultiply(dx, dx),
                    CantPathSearchPoint.NativeMultiply(dy, dy)));
            int quadrant = (int)CantPathSearchPoint.NativeMultiply(
                NativeAngle.Direction1b6f70(dx, dy, length), 57.295780181884766f) / 90;
            if ((uint)quadrant < 4) variant = quadrant;
        }
        var frame = NativeProducerPlacementInput.Prepare(desired,
            hero.CollisionSize, hero.PathingQueryMask, min, max, 32,
            texture != null, texture?.Width ?? 0, texture?.Height ?? 0,
            degrees, NativeConstants.DefaultPointEpsilon, 16, variant);
        var query = new PlacementQuery { Pyramid = Pyramid.Create(1, 1),
            CellQuery = (x, y, mask, strict) => PlacementCell(hero, x, y, mask, strict) };
        int level = _terrain.GetPlacementLevel(CellX(desired.X), CellY(desired.Y));
        producerFound = frame.TrySearchDefaultTerrain(query, desired, min,
            c => _terrain.GetPlacementLevel(c.X, c.Y), level, out var resolved);
        correctionFound = false;
        if (!producerFound&&allowCorrection)
        {
            // 635de0 correction -> 661d60 -> 633ec0: no relation/PathTex,
            // default callback636930, degenerate desired rectangle, budget32.
            var correction = NativePlacementSearchInput.Prepare(desired,
                desired.Y, desired.X, desired.Y, desired.X, min, max, 32,
                hero.CollisionSize, hero.PathingQueryMask);
            correctionFound = correction.TrySearchDefaultTerrain(query, desired, min,
                c => _terrain.GetPlacementLevel(c.X, c.Y), level, out resolved);
        }
        return new Vec2(resolved.X, resolved.Y);
    }

    NativeCellQueryResult PlacementCell(UnitLegacy hero, int x, int y, uint mask, bool strict)
    {
        if (!InBounds(x, y)) return new(true, false);
        if (_terrain.TryGetAuthoredWpmCell(x, y, out byte wpm)
            && (((uint)NativeWpmGrid.ToNativeHighByte(wpm) << 24) & mask) != 0)
            return new(true, false);
        if (!IsBasePathable(x,y,hero.MovementType,hero)) return new(true, false);
        // EP466: foot(1), horse(4), hover(8) use Presence0xca/query2.
        // The ordered native record adapter currently exposes this as Foot.
        MovementType recordMovement = hero.MovementType is MovementType.Horse or MovementType.Hover
            ? MovementType.Foot : hero.MovementType;
        if (TryProbeNativePathTexCell(x, y, recordMovement, hero, 0, null,
                out var result, inclusive: strict)) return result;
        if (TryProbeNativePresenceCell(x, y, recordMovement, hero, null,
                strict, out result)) return result;
        // Other overlay shapes retain their existing native-channel surface.
        if (!IsStaticPathable(x,y,hero.MovementType,hero)) return new(true, false);
        uint wanted = mask & 0x00ffffffu;
        for (int id = Cells[IndexOf(x, y)].ChainHead; id != -1; id = _nodes[id].Next)
        {
            var node = _nodes[id];
            if (node.UnitLegacy == hero || node.UnitLegacy is not { Alive: true, PathingEnabled: true }
                || node.UnitLegacy.State.Is(StateModType.DisableUnitCollision)) continue;
            if ((node.PresenceMask & wanted) != 0
                && (strict || UnitBlocksPathing(node.UnitLegacy, hero))) return new(true, false);
        }
        return new(false, false);
    }
}
