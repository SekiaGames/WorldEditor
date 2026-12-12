﻿using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;
using ET.OpenWC3.War3Formats;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public bool CanPlayerResumeConstruction(UnitLegacy worker, UnitLegacy structure)
    {
        ConstructionProgress progress = structure?.GetAbility<ConstructionProgress>();
        return worker?.Alive == true && !worker.Removed && !worker.State.Paused && !worker.Hidden
            && worker.CanMove && structure?.Alive == true && !structure.Removed
            && progress?.Style == ConstructionStyle.Human
            && worker.PlayerId == structure.PlayerId
            && WorkerCanBuild(worker, structure.TypeId);
    }

    public bool IssuePlayerResumeConstruction(UnitLegacy worker, UnitLegacy structure)
    {
        if (!CanPlayerResumeConstruction(worker, structure)) return false;
        if (worker.Current is ConstructionWorkOrder work && ReferenceEquals(work.Structure, structure)
            || worker.Current is ResumeConstructionOrder resume && ReferenceEquals(resume.Structure, structure))
            return true;
        worker.ForceIssue(new ResumeConstructionOrder(worker, structure,
            contactReached: (unit, footprint) => JassInteractionContactSystem.ObjectInteractionRangeReached(unit, structure,
                    JassInteractionContactSystem.RepairInteractionRange(unit, structure, unit.GetAbility<RuntimeRepairAbility>()))
                || JassInteractionContactSystem.InteractionTargetRecordReached(unit, footprint, structure)));
        return true;
    }

    public bool IssuePlayerRepair(UnitLegacy worker, UnitLegacy structure)
    {
        if (structure?.GetAbility<ConstructionProgress>() != null)
            return IssuePlayerResumeConstruction(worker, structure);
        if (!TryGetPlayerRepairParameters(worker, structure, out float repairTime,
                out float gold, out float lumber)) return false;
        if (worker.Current is PlayerRepairOrder repairing
            && ReferenceEquals(repairing.Structure, structure))
            return true;
        worker.ForceIssue(new PlayerRepairOrder(this, structure, repairTime, gold, lumber));
        return true;
    }

    public bool CanStartPlayerRepair(UnitLegacy worker, UnitLegacy structure) =>
        structure?.GetAbility<ConstructionProgress>() != null
            ? CanPlayerResumeConstruction(worker, structure)
            : TryGetPlayerRepairParameters(worker, structure, out _, out _, out _);

    internal bool TryGetPlayerRepairParameters(UnitLegacy worker, UnitLegacy structure,
        out float repairTime, out float gold, out float lumber, bool continuing = false)
    {
        repairTime = 0;
        gold = 0;
        lumber = 0;
        if (worker?.Alive != true || worker.Removed || worker.State.Paused || worker.Hidden
            || !worker.CanMove || structure?.Alive != true || structure.Removed
            || (!structure.IsBuilding && !structure.Identity.Is(Classification.Mechanical))
            || structure.IsBuilding && structure.GetAbility<ConstructionProgress>() != null
            || structure.Life >= structure.MaxLife - .01f)
            return false;
        RuntimeRepairAbility repair = worker.GetAbility<RuntimeRepairAbility>();
        if (repair == null || !(continuing
            ? repair.CanContinueRepairTarget(structure)
            : repair.CheckTarget(structure, structure.Pos))) return false;
        float costRatio = Math.Max(0, RuntimeAbilityNumbers.ReadFloat(
            repair.ObjectData, "DataA", Math.Max(1, repair.Level), 0f));
        float timeRatio = Math.Max(World.TickSeconds, RuntimeAbilityNumbers.ReadFloat(
            repair.ObjectData, "DataB", Math.Max(1, repair.Level), 0f));
        repairTime = Math.Max(World.TickSeconds, this.UnitRepairSeconds(structure.TypeId))
            * timeRatio;
        gold = Math.Max(0, this.UnitRepairGoldCost(structure.TypeId)) * costRatio;
        lumber = Math.Max(0, this.UnitRepairLumberCost(structure.TypeId)) * costRatio;
        PlayerState player = Player(worker.PlayerId);
        if (gold > 0 && player.States.GetValueOrDefault(1) <= 0
            || lumber > 0 && player.States.GetValueOrDefault(2) <= 0) return false;
        return true;
    }

    internal bool TryGetConstructionContactDebug(UnitLegacy worker, out string kind,
        out Vec2 movementTarget, out Vec2 structureCenter, out int structureId)
    {
        switch (worker?.Current)
        {
            case ConstructionWorkOrder build:
                kind = "build";
                movementTarget = build.Structure?.Pos ?? default;
                structureCenter = build.Structure?.Pos ?? default;
                structureId = build.Structure?.SimulationId ?? -1;
                return true;
            case ResumeConstructionOrder resume:
                kind = "resume";
                movementTarget = resume.Structure?.Pos ?? default;
                structureCenter = resume.Structure?.Pos ?? default;
                structureId = resume.Structure?.SimulationId ?? -1;
                return true;
            case PlayerRepairOrder repair:
                kind = "repair";
                movementTarget = repair.MovementTarget;
                structureCenter = repair.Structure?.Pos ?? default;
                structureId = repair.Structure?.SimulationId ?? -1;
                return true;
        }
        kind = "";
        movementTarget = default;
        structureCenter = default;
        structureId = -1;
        return false;
    }

    public bool TryGetPlayerBuildPlacement(UnitLegacy worker, string rawcode, Vec2 requested,
        PathingTextureMask mask, out Vec2 snapped, out string error,
        bool useOccupancySnapshot = false, bool includeOwnPending = false)
    {
        mask ??= ResolveConstructionMask(rawcode);
        snapped = SnapBuildPoint(requested, mask);
        error = null;
        if (worker == null || !worker.Alive || worker.Removed || !this.UnitIsBuilding(rawcode))
        {
            error = "该单位不能建造这个建筑。";
            return false;
        }
        if (!WorkerCanBuild(worker, rawcode))
        {
            error = "建造列表中没有这个建筑。";
            return false;
        }
        if (IsMineOverlayBuilding(rawcode))
        {
            UnitLegacy mine = FindNeutralConstructionMine(requested);
            if (mine == null)
            {
                error = "必须建造在未被占用的金矿上。";
                return false;
            }
            snapped = mine.Pos;
            return true;
        }
        if (!CanPlaceBuilding(worker, snapped, mask, this.UnitFootprintRadius(rawcode), rawcode))
        {
            error = "无法在这里建造。";
            return false;
        }
        return true;
    }

    public bool IssuePlayerBuild(UnitLegacy worker, string rawcode, Vec2 requested,
        PathingTextureMask mask, out Vec2 snapped, out string error,
        bool useOccupancySnapshot = false, bool queued = false) =>
        IssuePlayerBuild(worker, rawcode, requested, mask, out snapped, out _, out error,
            useOccupancySnapshot, queued);

    public bool IssuePlayerBuild(UnitLegacy worker, string rawcode, Vec2 requested,
        PathingTextureMask mask, out Vec2 snapped, out UnitLegacy structure, out string error,
        bool useOccupancySnapshot = false, bool queued = false)
    {
        structure = null;
        mask ??= ResolveConstructionMask(rawcode);
        if (!TryGetPlayerBuildPlacement(worker, rawcode, requested, mask, out snapped,
                out error, useOccupancySnapshot, includeOwnPending: true))
            return false;
        if (!TryGetPlayerBuildPrerequisites(worker, rawcode, out error)) return false;
        int gold = this.UnitGoldCost(rawcode);
        int lumber = this.UnitLumberCost(rawcode);
        ConstructionStyle style = worker.RaceId switch
        {
            1 => ConstructionStyle.Human,
            2 => ConstructionStyle.Orc,
            3 => ConstructionStyle.Undead,
            4 => ConstructionStyle.NightElf,
            _ => ConstructionStyle.Neutral,
        };
        float duration = Math.Max(World.TickSeconds, this.UnitBuildTime(rawcode));
        void CompletedOrCancelled(UnitLegacy built, bool completed)
        {
            if (completed)
            {
                if (World?.Scene is { } buildScene)
                    EventSystem.Instance.Publish(buildScene, new War3ConstructionFinished { Building = built });
                return;
            }
            RefundResources(worker.PlayerId, gold, lumber);
        }
        if (!TrySpendResources(worker.PlayerId, gold, lumber))
        {
            error = "资源不足。";
            return false;
        }
        if (IsMineOverlayBuilding(rawcode))
        {
            UnitLegacy neutralMine = FindNeutralConstructionMine(snapped, 64f);
            structure = neutralMine == null ? null
                : ReplaceNeutralGoldMineInstant(neutralMine, rawcode,
                    Player(worker.PlayerId));
            if (structure == null)
            {
                RefundResources(worker.PlayerId, gold, lumber);
                error = "必须建造在未被占用的金矿上。";
                return false;
            }
            var mineProgress = new ConstructionProgress(duration, worker, style,
                CompletedOrCancelled, 0.1f)
            {
                BaseGoldCost = gold,
                BaseLumberCost = lumber,
                TrySpendResources = TrySpendResources,
            };
            structure.AddAbilityAndInitialize(mineProgress);
            AttachConstructionWorker(structure, worker);
            return true;
        }

        bool foundationStarted = false;
        UnitLegacy foundation = null;
        string failure = null;
        void RefundBeforeFoundation(UnitLegacy _)
        {
            if (foundationStarted) return;
            RefundResources(worker.PlayerId, gold, lumber);
        }
        Vec2 buildPoint = snapped;
        var pathingTarget = mask == null ? null : new CPathingFootprint(buildPoint, mask);
        float pointCompletion = mask == null
            ? CollisionSystem.PhysicalRadius(worker.CollisionSize) : 0f;
        var order = new BuildOrder(buildPoint, (builder, point) =>
        {
            if (!CanPlaceBuilding(builder, point, mask, this.UnitFootprintRadius(rawcode), rawcode))
            {
                failure = "无法在这里建造。";
                {}
                return null;
            }
            UnitLegacy building = UnitFactory.Create(Objects, rawcode, builder.PlayerId, point,
                -MathF.PI * 0.5f, hpPercent: 10, bind: World.BindCreatedUnit);
            if (building == null)
            {
                failure = "建筑模型缺失。";
                return null;
            }
            World.Spawn(building);
            var progress = new ConstructionProgress(duration, builder, style,
                CompletedOrCancelled, 0.1f)
            {
                BaseGoldCost = gold,
                BaseLumberCost = lumber,
                TrySpendResources = TrySpendResources,
            };
            building.AddAbilityAndInitialize(progress);
            progress.TryAttachWorker(builder);
            foundation = building;
            foundationStarted = true;
            return new ConstructionWorkOrder(building);
        }, RefundBeforeFoundation, pointCompletion, pathingTarget)
        {
            JassOrderId = JassFourCc.FourCC(rawcode),
        };
        if (queued) worker.Issue(order, true);
        else worker.ForceIssue(order);
        structure = foundation;
        error = failure;
        return true;
    }

    public bool AttachConstructionWorker(UnitLegacy structure, UnitLegacy worker)
    {
        if (structure == null || worker == null || worker.Removed || !worker.Alive) return false;
        ConstructionProgress progress = structure.GetAbility<ConstructionProgress>();
        if (progress == null) return false;
        progress.TryAttachWorker(worker);
        worker.ForceIssue(new ConstructionWorkOrder(structure));
        return true;
    }

    public bool TryGetItemBuildPlacement(UnitLegacy owner, string rawcode, Vec2 requested,
        PathingTextureMask mask, out Vec2 snapped, out string error)
    {
        mask ??= ResolveConstructionMask(rawcode);
        snapped = SnapBuildPoint(requested, mask);
        error = null;
        if (owner == null || !owner.Alive || owner.Removed || !this.UnitIsBuilding(rawcode))
        {
            error = "该物品无法建造这个建筑。";
            return false;
        }
        if (IsMineOverlayBuilding(rawcode))
        {
            error = "该物品不能用于覆盖金矿。";
            return false;
        }
        if (!CanPlaceBuilding(owner, snapped, mask, this.UnitFootprintRadius(rawcode), rawcode))
        {
            error = "无法在这里建造。";
            return false;
        }
        return true;
    }

    public bool IssueItemBuild(UnitLegacy owner, string rawcode, Vec2 requested, PathingTextureMask mask,
        float abilityDuration, out Vec2 snapped, out string error) =>
        IssueItemBuild(owner, rawcode, requested, mask, abilityDuration, out snapped, out _, out error);

    public bool IssueItemBuild(UnitLegacy owner, string rawcode, Vec2 requested, PathingTextureMask mask,
        float abilityDuration, out Vec2 snapped, out UnitLegacy structure, out string error)
    {
        structure = null;
        mask ??= ResolveConstructionMask(rawcode);
        if (!TryGetItemBuildPlacement(owner, rawcode, requested, mask, out snapped, out error))
            return false;
        structure = UnitFactory.Create(Objects, rawcode, owner.PlayerId, snapped,
            -MathF.PI * 0.5f, hpPercent: 10);
        if (structure == null)
        {
            error = "建筑模型缺失。";
            return false;
        }
        World.Spawn(structure);
        var progress = new ConstructionProgress(Math.Max(0.5f, abilityDuration),
            null, ConstructionStyle.Neutral, null, 0.1f)
        {
            BaseGoldCost = this.UnitGoldCost(rawcode),
            BaseLumberCost = this.UnitLumberCost(rawcode),
            TrySpendResources = TrySpendResources,
        };
        structure.AddAbilityAndInitialize(progress);
        return true;
    }

    bool TryGetPlayerBuildPrerequisites(UnitLegacy worker, string rawcode, out string error)
    {
        error = null;
        if (worker == null || !worker.Alive || worker.Removed
            || !this.UnitIsBuilding(rawcode) || !WorkerCanBuild(worker, rawcode))
        {
            error = "该单位不能建造这个建筑。";
            return false;
        }
        if (!MeetsPlayerRequirements(worker.PlayerId, rawcode))
        {
            error = "尚未满足建造条件。";
            return false;
        }
        int food = this.UnitFoodUsed(rawcode);
        if (food > 0 && this.CurrentFoodUsed(worker.PlayerId) + food > this.CurrentFoodCap(worker.PlayerId))
        {
            error = "食物不足。";
            return false;
        }
        return CanSpendResources(worker.PlayerId,
            this.UnitGoldCost(rawcode), this.UnitLumberCost(rawcode), out error);
    }

    public bool CancelPlayerConstruction(UnitLegacy structure) =>
        structure?.GetAbility<ConstructionProgress>()?.CancelConstruction() == true;

    public bool TryFindConstructionMineSite(Vec2 requested, float radius, out Vec2 site)
    {
        UnitLegacy mine = FindNeutralConstructionMine(requested, radius);
        site = mine?.Pos ?? requested;
        return mine != null;
    }

    internal bool WorkerCanBuild(UnitLegacy worker, string rawcode) =>
        this.UnitBuilds(worker.TypeId, rawcode);

    bool IsMineOverlayBuilding(string rawcode) => this.UnitConsumesMine(rawcode);

    internal UnitLegacy ReplaceNeutralGoldMineInstant(UnitLegacy source, string rawcode, PlayerState player)
    {
        if (source?.Alive != true || source.Removed || player == null
            || !GoldMineIdentity.IsOrdinary(source) || !IsMineOverlayBuilding(rawcode)) return null;
        UnitLegacy linked = source.GetAbility<CAbilityGoldMine>()?.OverlayCc;
        if (linked?.Alive == true && !linked.Removed)
            return linked.PlayerId == player.Id && linked.TypeId.Equals(rawcode,
                StringComparison.OrdinalIgnoreCase) ? linked : null;
        if (Objects?.Get(rawcode) == null) return null;
        int resources = source.ResourceAmount;
        Vec2 point = source.Pos;
        float facing = source.Facing;
        UnitLegacy mine = UnitFactory.Create(Objects, rawcode, player.Number, point, facing, bind: World.BindCreatedUnit);
        if (mine == null) return null;
        mine.ResourceAmount = resources;
        mine.PathingTexture = ResolveConstructionMask(rawcode) ?? source.PathingTexture;
        World.Spawn(mine);
        UnitSpawnPrep.AfterSpawn(World, mine);
        mine.AddAbilityAndInitialize(new RuntimeGoldMineOverlayRestoration(Objects, source));
        source.Hidden = true;
        return mine;
    }

    internal UnitLegacy EntangleGoldMineUnit(UnitLegacy hall, UnitLegacy mine)
    {
        ConstructionProgress progress = hall?.GetAbility<ConstructionProgress>();
        if (hall?.Alive != true || mine?.Alive != true
            || hall.TypeId?.ToLowerInvariant() is not ("etol" or "etoa" or "etoe")
            || !GoldMineIdentity.IsOrdinary(mine)
            || progress != null && !progress.IsFinished) return null;
        return ReplaceNeutralGoldMineInstant(mine, GoldMineIdentity.EntangledType,
            Player(hall.PlayerId));
    }

    public bool EntangleGoldMine(UnitLegacy hall, UnitLegacy mine) => EntangleGoldMineUnit(hall, mine) != null;

    void TryAutoEntangleGoldMine(UnitLegacy hall)
    {
        if (hall?.TypeId?.ToLowerInvariant() is not ("etol" or "etoa" or "etoe")) return;
        UnitLegacy mine = null;
        float bestDistance = 900f;
        foreach (UnitLegacy unit in World.Units)
        {
            if (unit == null || !unit.Alive || unit.Removed
                || !GoldMineIdentity.IsOrdinary(unit)) continue;
            float distance = Vec2.Dist(unit.Pos, hall.Pos);
            if (distance > bestDistance) continue;
            bestDistance = distance;
            mine = unit;
        }
        if (mine != null) EntangleGoldMine(hall, mine);
    }

    UnitLegacy FindNeutralConstructionMine(Vec2 requested, float radius = 256f)
    {
        UnitLegacy best = null;
        float bestDistance = radius;
        foreach (UnitLegacy unit in World.Units)
        {
            if (unit == null || !unit.Alive || unit.Removed || unit.Hidden) continue;
            if (!GoldMineIdentity.IsOrdinary(unit) || unit.ResourceAmount <= 0) continue;
            float distance = Vec2.Dist(unit.Pos, requested);
            if (distance > bestDistance) continue;
            bestDistance = distance;
            best = unit;
        }
        return best;
    }

    readonly Dictionary<string, PathingTextureMask> _constructionMasks =
        new(StringComparer.OrdinalIgnoreCase);

    public PathingTextureMask ResolveConstructionMask(string rawcode)
    {
        string pathTex = (this.UnitObjectData(rawcode)?.GetString("pathTex", "") ?? "").Trim();
        if (pathTex.Length == 0 || pathTex == "_") return null;
        if (_constructionMasks.TryGetValue(pathTex, out PathingTextureMask cached)) return cached;
        PathingTextureMask mask = ET.OpenWC3.Pathing.PathingTextureCatalog.Get(pathTex);
        _constructionMasks[pathTex] = mask;
        return mask;
    }

    static Vec2 SnapBuildPoint(Vec2 requested, PathingTextureMask mask) =>
        new(MathF.Round(requested.X / 32f) * 32f, MathF.Round(requested.Y / 32f) * 32f);

    public bool CanPlaceBuilding(UnitLegacy worker, Vec2 point, PathingTextureMask mask, float collision,
        string rawcode)
    {
        TerrainGrid terrain = World?.Terrain;
        if (terrain == null || !terrain.Contains(point.X, point.Y)) return false;
        UnitTypeData data = this.UnitObjectData(rawcode);
        IReadOnlyList<string> required = PlacementTokens(data?.GetString("requirePlace", ""));
        IReadOnlyList<string> prevented = PlacementTokens(
            data?.GetString("preventPlace", "unbuildable") ?? "unbuildable");
        bool requiresBlight = ContainsToken(required, "blighted");
        bool requiresWater = ContainsToken(required, "water");
        bool requiresLand = ContainsToken(required, "land");

        if (mask?.Cells is { Length: > 0 })
        {
            var view = new PathingTextureView(mask);
            int centerX = terrain.CellX(point.X), centerY = terrain.CellY(point.Y);
            for (int y = 0; y < view.Height; y++)
            for (int x = 0; x < view.Width; x++)
            {
                if ((view[x, y] & PathingTextureBits.Unbuildable) == 0) continue;
                int cx = centerX + x - view.Width / 2;
                int cy = centerY + y - view.Height / 2;
                if (!PlacementFlagsAllowed(terrain.GetPathing(cx, cy), required, prevented,
                    requiresBlight, requiresWater, requiresLand)) return false;
            }
            return true;
        }

        int cells = FootprintPathingCells(collision);
        int centerCellX = terrain.CellX(point.X), centerCellY = terrain.CellY(point.Y);
        int half = cells / 2;
        for (int y = centerCellY - half; y < centerCellY - half + cells; y++)
        for (int x = centerCellX - half; x < centerCellX - half + cells; x++)
        {
            if (!PlacementFlagsAllowed(terrain.GetPathing(x, y), required, prevented,
                requiresBlight, requiresWater, requiresLand)) return false;
        }
        return true;
    }

    [StaticField]
    static readonly string[] NoPlacementTokens = Array.Empty<string>();

    static IReadOnlyList<string> PlacementTokens(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return NoPlacementTokens;
        string[] parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries
            | StringSplitOptions.TrimEntries);
        return parts.Length == 0 ? NoPlacementTokens : parts;
    }

    static bool ContainsToken(IReadOnlyList<string> values, string expected)
    {
        for (int index = 0; index < values.Count; index++)
            if (values[index].Equals(expected, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static bool PlacementFlagsAllowed(PathingFlags flags, IReadOnlyList<string> required,
        IReadOnlyList<string> prevented, bool requiresBlight, bool requiresWater, bool requiresLand)
    {
        if (requiresBlight && (flags & PathingFlags.Blighted) == 0
            || requiresWater && (flags & PathingFlags.Water) == 0
            || requiresLand && (flags & PathingFlags.Land) == 0) return false;
        for (int index = 0; index < prevented.Count; index++)
        {
            string rule = prevented[index];
            if (rule.Equals("unbuildable", StringComparison.OrdinalIgnoreCase)
                && (flags & PathingFlags.Buildable) == 0) return false;
            if (rule.Equals("unwalkable", StringComparison.OrdinalIgnoreCase)
                && (flags & PathingFlags.Walkable) == 0) return false;
            if (rule.Equals("unflyable", StringComparison.OrdinalIgnoreCase)
                && (flags & PathingFlags.Flyable) == 0) return false;
            if (rule.Equals("blighted", StringComparison.OrdinalIgnoreCase)
                && (flags & PathingFlags.Blighted) != 0) return false;
            if (rule.Equals("unblighted", StringComparison.OrdinalIgnoreCase)
                && (flags & PathingFlags.Blighted) == 0) return false;
        }
        return true;
    }

    static int FootprintPathingCells(float collisionSize)
    {
        if (collisionSize < 16f) return 1;
        if (collisionSize < 32f) return 2;
        if (collisionSize < 48f) return 3;
        return 4;
    }



    public sealed class PlayerRepairOrder : COrder
    {
        public override string WorkAnimation => _arrived ? "Attack" : null;

        internal readonly JassGameNatives _owner;
        internal readonly UnitLegacy _structure;
        internal readonly float _lifePerSecond;
        internal readonly float _totalGold;
        internal readonly float _totalLumber;
        internal CPathingFootprint _pathingTarget;
        internal MovementExecution _move;
        internal float _goldAcc;
        internal float _lumberAcc;
        internal bool _arrived;
        internal RuntimeRepairAbility _repair;
        internal Vec2 _approachTarget;
        internal float _approachFacing, _approachExtent, _approachRange;
        internal int _approachOverlay;

        public PlayerRepairOrder(JassGameNatives owner, UnitLegacy structure, float repairTime,
            float totalGold, float totalLumber)
        {
            _owner = owner;
            _structure = structure;
            _lifePerSecond = structure.MaxLife / repairTime;
            _totalGold = totalGold;
            _totalLumber = totalLumber;
        }

        public override string ToString() => "修理";

        public Vec2 MovementTarget => _move?.MovementTarget ?? _structure.Pos;

        public UnitLegacy Structure => _structure;
    }
}