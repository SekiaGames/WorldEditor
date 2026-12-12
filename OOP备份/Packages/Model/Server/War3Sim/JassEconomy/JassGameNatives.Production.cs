using System;
using System.Collections.Generic;
using System.Linq;
using ET.StandalonePathing.Sim;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public bool IssuePlayerTrain(UnitLegacy producer, string rawcode, out string error) =>
        IssuePlayerTrain(producer?.PlayerId ?? -1, producer, rawcode, out error);

    public int IssuePlayerTrain(int requestingPlayerId, IReadOnlyList<UnitLegacy> producers,
        string rawcode, out string error)
    {
        error = null;
        int started = 0;
        if (producers == null) return 0;
        for (int index = 0; index < producers.Count; index++)
        {
            if (IssuePlayerTrain(requestingPlayerId, producers[index], rawcode, out string current))
            {
                started++;
                continue;
            }
            error = current;
            if (current is "金币不足。" or "木材不足。" or "食物不足。") break;
        }
        return started;
    }

    public bool IssuePlayerTrain(int requestingPlayerId, UnitLegacy producer, string rawcode,
        out string error)
    {
        error = null;
        if (producer == null || !producer.Alive || producer.Removed
            || !World.CanControl(producer, requestingPlayerId)
            || !producer.IsBuilding
            || producer.GetAbility<ConstructionProgress>() != null
            || !this.UnitTrains(producer.TypeId, rawcode))
        {
            error = "该建筑不能训练这个单位。";
            return false;
        }

        RuntimeProductionQueueAbility queue = producer.GetAbility<RuntimeProductionQueueAbility>();
        if (queue == null)
        {
            queue = new RuntimeProductionQueueAbility();
            if (!producer.AddAbilityAndInitialize(queue))
            {
                error = "该建筑没有训练队列。";
                return false;
            }
        }
        if (queue.Count >= 7)
        {
            error = "训练队列已满。";
            return false;
        }

        int playerId = producer.PlayerId;
        if (!IsUnitAvailableForPlayer(playerId, rawcode))
        {
            error = "尚未满足训练条件。";
            return false;
        }
        if (!CanTrainUnitWithinLimit(playerId, rawcode, out error)) return false;
        int food = this.UnitFoodUsed(rawcode);
        if (food > 0 && this.CurrentFoodUsed(playerId) + food > this.CurrentFoodCap(playerId))
        {
            error = "食物不足。";
            return false;
        }

        int gold = this.UnitGoldCost(rawcode);
        int lumber = this.UnitLumberCost(rawcode);
        PlayerState available = Player(playerId);
        if (gold > available.Gold)
        {
            error = "金币不足。";
            return false;
        }
        if (lumber > available.Lumber)
        {
            error = "木材不足。";
            return false;
        }

        this.AddResources(playerId, -gold, -lumber);
        var job = new RuntimeProductionQueueAbility.Job(rawcode,
            Math.Max(0.1f, this.UnitBuildTime(rawcode)),
            playerId: playerId, refundGold: gold, refundLumber: lumber,
            workUnit: producer, reservedFood: food);
        if (!queue.Enqueue(job))
        {
            ResolveProductionJob(job, false);
            error = "训练队列已满。";
            return false;
        }
        return true;
    }

    public void ResolveProductionJob(RuntimeProductionQueueAbility.Job job, bool completed)
    {
        if (job.Rawcode == null) return;
        switch (job.Kind)
        {
            case RuntimeProductionQueueAbility.JobKind.Training:
                if (completed) return;
                this.AddResources(job.PlayerId, job.RefundGold, job.RefundLumber);
                FireTrainingEvent(GameEvent.UnitTrainCancel, job.WorkUnit, null);
                return;
            case RuntimeProductionQueueAbility.JobKind.Research:
                if (completed && job.WorkUnit?.Alive == true)
                {
                    SetPlayerTechLevel(job.PlayerId, JassFourCc.FourCC(job.Rawcode), job.ResearchLevel);
                    if (World?.Scene is { } researchScene)
                        EventSystem.Instance.Publish(researchScene, new War3ResearchCompleted
                        {
                            Player = job.PlayerId, UpgradeId = job.Rawcode, Level = job.ResearchLevel,
                        });
                    return;
                }
                this.AddResources(job.PlayerId, job.RefundGold, job.RefundLumber);
                return;
            case RuntimeProductionQueueAbility.JobKind.BuildingUpgrade:
                if (completed && job.WorkUnit?.Alive == true)
                {
                    UnitLegacy upgraded = ReplaceBuilding(job.WorkUnit, job.Rawcode);
                    if (World?.Scene is { } upgradeScene)
                        EventSystem.Instance.Publish(upgradeScene, new War3BuildingUpgraded
                        {
                            Previous = job.WorkUnit, Replacement = upgraded, TargetRawcode = job.Rawcode,
                        });
                    return;
                }
                this.AddResources(job.PlayerId, job.RefundGold, job.RefundLumber);
                return;
            case RuntimeProductionQueueAbility.JobKind.Revival:
                if (completed && job.Altar?.Alive == true && !job.Altar.Removed
                    && job.ReviveHero?.CompleteRevive() == true) return;
                job.ReviveHero?.CancelRevive();
                RefundResources(job.PlayerId, job.RefundGold, job.RefundLumber);
                return;
        }
    }
    static float SpawnDistanceSquared(Vec2 a, Vec2 b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    public UnitLegacy TryFinishTraining(UnitLegacy producer, string rawcode)
    {
        if (producer?.Alive != true || producer.Removed) return null;
        UnitLegacy trained = UnitFactory.Create(Objects, rawcode, producer.PlayerId,
            producer.Pos, producer.Facing, bind: World.BindCreatedUnit);
        if (trained != null) Log.Info($"[SIM] 训练成功 {rawcode} => {trained.TypeId} pos={trained.Pos}");
        if (trained == null)
        {
            Log.Info($"[SIM] 训练失败 {rawcode} producer={producer.TypeId} 无单位数据");
            return null;
        }
        Vec2 spawn = producer.Pos;
        if (World.PathingMap != null
            && !World.PathingMap.TryResolveProducedUnitPlacement(trained, producer, out spawn))
        {
            if (!World.PathingMap.TryResolveSpawnPlacement(trained, producer.Pos, out spawn)
                || SpawnDistanceSquared(spawn, producer.Pos) < 1f)
            {
                spawn = producer.Pos;
                for (int ring = 1; ring <= 10 && SpawnDistanceSquared(spawn, producer.Pos) < 96f * 96f; ring++)
                {
                    for (int step = 0; step < 16; step++)
                    {
                        float angle = step * MathF.PI / 8f;
                        var candidate = new Vec2(producer.Pos.X + MathF.Cos(angle) * ring * 64f,
                            producer.Pos.Y + MathF.Sin(angle) * ring * 64f);
                        if (World.PathingMap.IsFootprintBlockedInclusive(candidate,
                            trained.MovementType, trained.CollisionSize, trained)) continue;
                        spawn = candidate;
                        break;
                    }
                }
            }
        }
        if (World.PathingMap != null && SpawnDistanceSquared(spawn, producer.Pos) < 96f * 96f)
        {
            for (int ring = 1; ring <= 10; ring++)
            {
                bool placed = false;
                for (int step = 0; step < 16; step++)
                {
                    float angle = step * MathF.PI / 8f;
                    var candidate = new Vec2(producer.Pos.X + MathF.Cos(angle) * ring * 64f,
                        producer.Pos.Y + MathF.Sin(angle) * ring * 64f);
                    if (World.PathingMap.IsFootprintBlockedInclusive(candidate,
                        trained.MovementType, trained.CollisionSize, trained)) continue;
                    spawn = candidate;
                    placed = true;
                    break;
                }
                if (placed) break;
            }
        }
        trained.Pos = spawn;
        World.Spawn(trained);
        Log.Info($"[SIM] Spawn后 {trained.TypeId} hero={trained.IsHero} 在册={World.Units.Contains(trained)} 世界数={World.Units.Count}");
        if (trained.IsHero)
        {
            trained.Life = trained.MaxLife;
            trained.Mana = trained.MaxMana;
            MeleeGrantItemsToHero(trained);
        }
        if (producer.RallyPoint is Vec2 rally && trained.CanMove)
        {
            if (!TryIssueRallyHarvest(trained, rally))
                trained.ForceIssue(new COrderTarget(rally, 851986) { IsRallyMove = true });
        }
        return trained;
    }

    internal bool TryRallyHarvestForTest(UnitLegacy worker, Vec2 rally) => TryIssueRallyHarvest(worker, rally);

    readonly Dictionary<int, int> _meleeTwinkedHeroes = new();

    public void ResetMeleeHeroTwink(int playerId) => _meleeTwinkedHeroes.Remove(playerId);

    public bool MeleeGrantItemsToHero(UnitLegacy hero)
    {
        if (hero?.Alive != true || hero.Removed || !hero.IsHero || hero.IsIllusion)
            return false;
        int playerId = hero.PlayerId;
        int twinked = _meleeTwinkedHeroes.GetValueOrDefault(playerId);
        if (twinked >= MeleeRules.MaxTwinkedHeroes) return false;
        ItemRef item = this.CreateItemEntity(MeleeRules.HeroTwinkItem, hero.Pos);
        if (item == null) return false;
        if (!this.TryAddInventoryItem(hero, item, -1, false))
        {
            this.RemoveItemEntity(item);
            return false;
        }
        _meleeTwinkedHeroes[playerId] = twinked + 1;
        return true;
    }

    // 客户端 RallyPointDisplay.CanSet：建筑、未在建、不是载具，且能产出/研究。
    [StaticField]
    static readonly string[] RallyProducerFields = { "Trains", "Upgrade", "Researches" };

    public static bool CanSetRally(UnitLegacy unit, War3ObjectData objects)
    {
        if (unit == null || !unit.Alive || unit.Removed || !unit.IsBuilding) return false;
        if (unit.TransportUnit != null) return false;
        if (unit.GetAbility<ConstructionProgress>() != null) return false;
        if (unit.GetAbility<RuntimeProductionQueueAbility>() != null) return true;
        foreach (string field in RallyProducerFields)
        {
            string actions = objects?.Get(unit.TypeId)?.GetString(field);
            if (!string.IsNullOrWhiteSpace(actions) && actions != "_") return true;
        }
        return false;
    }

    // 客户端 TryIssueRallyHarvest：集结点落在金矿/树上时，训练出的工人直接转采集。
    bool TryIssueRallyHarvest(UnitLegacy worker, Vec2 rally)
    {
        if (!CanHarvest(worker)) return false;
        UnitLegacy mine = null;
        float mineDistance = 256f;
        foreach (UnitLegacy unit in World.Units)
        {
            if (!JassIdleWorkerSystem.IsAvailableGoldMine(this, unit) || !JassIdleWorkerSystem.IsGoldMineUnit(this, unit)) continue;
            float distance = Vec2.Dist(unit.Pos, rally);
            if (distance >= mineDistance) continue;
            mine = unit;
            mineDistance = distance;
        }
        if (mine != null)
            return CanHarvestGold(worker, mine) && IssuePlayerHarvest(worker, mine, mine.Pos);
        if (CanHarvestLumber(worker))
        {
            int tree = FindHarvestTree(rally, 256f);
            if (tree >= 0) return IssuePlayerHarvest(worker, tree);
        }
        return false;
    }

    public UnitLegacy TrySpawnSoldUnit(int playerId, string rawcode, UnitLegacy shop)
    {
        if (shop == null || shop.Removed) return null;
        UnitLegacy sold = UnitFactory.Create(Objects, rawcode, playerId, shop.Pos, shop.Facing, bind: World.BindCreatedUnit);
        if (sold == null) return null;
        Vec2 spawn = shop.Pos;
        if (World.PathingMap != null
            && !World.PathingMap.TryResolveProducedUnitPlacement(sold, shop, out spawn))
            spawn = shop.Pos;
        sold.Pos = spawn;
        World.Spawn(sold);
        if (sold.IsHero)
        {
            sold.Life = sold.MaxLife;
            sold.Mana = sold.MaxMana;
            MeleeGrantItemsToHero(sold);
        }
        return sold;
    }

    void FireTrainingEvent(GameEvent gameEvent, UnitLegacy producer, UnitLegacy trained)
    {
        if (producer?.World == null) return;
        EventBus.Fire(World, new EventContext
        {
            Event = gameEvent,
            Source = producer,
            Target = trained ?? producer,
            TriggerUnit = trained ?? producer,
            TriggerPlayerId = producer.PlayerId,
            TrainedUnit = trained,
            TrainedUnitTypeId = trained == null ? 0 : JassFourCc.FourCC(trained.TypeId),
        });
    }

    public bool CanPlayerResearch(int playerId, UnitLegacy building, string rawcode,
        out string error)
    {
        error = null;
        if (building == null || !building.Alive || building.Removed
            || !World.CanControl(building, playerId)
            || !building.IsBuilding
            || building.GetAbility<ConstructionProgress>() != null
            || !this.UnitResearches(building.TypeId, rawcode))
        {
            error = "该建筑不能研究这项科技。";
            return false;
        }
        playerId = building.PlayerId;
        int level = GetPlayerTechLevel(playerId, rawcode);
        if (level >= Math.Max(1, this.UpgradeMaxLevel(rawcode)))
        {
            error = "该科技已研究完成。";
            return false;
        }
        RuntimeProductionQueueAbility queue = building.GetAbility<RuntimeProductionQueueAbility>();
        if (queue?.Count >= 7)
        {
            error = "生产队列已满。";
            return false;
        }
        if (queue?.Jobs.Any(job => job.Kind == RuntimeProductionQueueAbility.JobKind.BuildingUpgrade) == true)
        {
            error = "该建筑正在升级。";
            return false;
        }
        if (HasPlayerResearchReservation(playerId, rawcode))
        {
            error = "该科技正在研究。";
            return false;
        }
        if (!MeetsUpgradeRequirements(playerId, rawcode))
        {
            error = "尚未满足研究条件。";
            return false;
        }
        return true;
    }

    public bool IssuePlayerResearch(int playerId, UnitLegacy building, string rawcode,
        out string error)
    {
        if (!CanPlayerResearch(playerId, building, rawcode, out error)) return false;
        playerId = building.PlayerId;
        int next = GetPlayerTechLevel(playerId, rawcode) + 1;
        int gold = Math.Max(0, this.UpgradeGoldCost(rawcode, next));
        int lumber = Math.Max(0, this.UpgradeLumberCost(rawcode, next));
        PlayerState available = Player(playerId);
        if (gold > available.Gold)
        {
            error = "金币不足。";
            return false;
        }
        if (lumber > available.Lumber)
        {
            error = "木材不足。";
            return false;
        }

        this.AddResources(playerId, -gold, -lumber);
        RuntimeProductionQueueAbility queue = building.GetAbility<RuntimeProductionQueueAbility>();
        if (queue == null)
        {
            queue = new RuntimeProductionQueueAbility();
            if (!building.AddAbilityAndInitialize(queue))
            {
                this.AddResources(playerId, gold, lumber);
                error = "该建筑没有生产队列。";
                return false;
            }
        }
        var job = new RuntimeProductionQueueAbility.Job(rawcode,
            Math.Max(0.1f, this.UpgradeSeconds(rawcode, next)),
            playerId: playerId, refundGold: gold, refundLumber: lumber,
            workUnit: building,
            isResearch: true,
            researchLevel: next);
        if (!queue.Enqueue(job))
        {
            ResolveProductionJob(job, false);
            error = "无法开始研究。";
            return false;
        }
        return true;
    }

    public bool IssuePlayerUpgrade(int playerId, UnitLegacy building, string targetRawcode,
        out string error)
    {
        error = null;
        if (building == null || !building.Alive || building.Removed
            || !World.CanControl(building, playerId)
            || !building.IsBuilding
            || building.GetAbility<ConstructionProgress>() != null
            || !this.UnitIsBuilding(targetRawcode)
            || !this.UnitUpgradeTargets(building.TypeId, targetRawcode))
        {
            error = "该建筑不能进行这项升级。";
            return false;
        }
        playerId = building.PlayerId;
        RuntimeProductionQueueAbility queue = building.GetAbility<RuntimeProductionQueueAbility>();
        if (queue?.Count > 0)
        {
            error = "生产队列不为空。";
            return false;
        }
        if (!MeetsPlayerRequirements(playerId, targetRawcode))
        {
            error = "尚未满足升级条件。";
            return false;
        }
        int gold = Math.Max(0, this.UnitGoldCost(targetRawcode) - this.UnitGoldCost(building.TypeId));
        int lumber = Math.Max(0, this.UnitLumberCost(targetRawcode) - this.UnitLumberCost(building.TypeId));
        PlayerState available = Player(playerId);
        if (gold > available.Gold)
        {
            error = "金币不足。";
            return false;
        }
        if (lumber > available.Lumber)
        {
            error = "木材不足。";
            return false;
        }

        this.AddResources(playerId, -gold, -lumber);
        if (queue == null)
        {
            queue = new RuntimeProductionQueueAbility();
            if (!building.AddAbilityAndInitialize(queue))
            {
                this.AddResources(playerId, gold, lumber);
                error = "该建筑没有生产队列。";
                return false;
            }
        }
        var job = new RuntimeProductionQueueAbility.Job(targetRawcode,
            Math.Max(0.1f, this.UnitBuildTime(targetRawcode)),
            playerId: playerId, refundGold: gold, refundLumber: lumber,
            workUnit: building,
            kind: RuntimeProductionQueueAbility.JobKind.BuildingUpgrade);
        if (!queue.Enqueue(job))
        {
            ResolveProductionJob(job, false);
            error = "无法开始升级。";
            return false;
        }
        return true;
    }

    UnitLegacy ReplaceBuilding(UnitLegacy building, string targetRawcode)
    {
        if (building?.World == null) return null;
        UnitLegacy replacement = UnitFactory.Create(Objects, targetRawcode, building.PlayerId,
            building.Pos, building.Facing, bind: World.BindCreatedUnit);
        if (replacement == null) return null;
        float lifeRatio = building.MaxLife > 0 ? building.Life / building.MaxLife : 1f;
        replacement.Life = Math.Clamp(lifeRatio, 0.01f, 1f) * replacement.MaxLife;
        if (replacement.MaxMana > 0)
        {
            float manaRatio = building.MaxMana > 0 ? building.Mana / building.MaxMana : 1f;
            replacement.Mana = Math.Clamp(manaRatio, 0f, 1f) * replacement.MaxMana;
        }
        replacement.ResourceAmount = building.ResourceAmount;
        Vec2? rally = building.RallyPoint;
        object rallyWidget = building.RallyWidget;
        Log.Info($"[UPGRADE] 替换建筑 {building.TypeId}->{targetRawcode} 旧={building.SimulationId} 新={replacement.SimulationId}");
        World.RemoveUnitSilent(building);
        World.Spawn(replacement);
        if (rally.HasValue) replacement.SetRallyPoint(rally.Value, rallyWidget);
        return replacement;
    }

    bool HasPlayerResearchReservation(int playerId, string rawcode)
    {
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (unit.Removed || unit.PlayerId != playerId) continue;
            IReadOnlyList<RuntimeProductionQueueAbility.Job> jobs =
                unit.GetAbility<RuntimeProductionQueueAbility>()?.Jobs;
            if (jobs == null) continue;
            for (int index = 0; index < jobs.Count; index++)
            {
                if (jobs[index].IsResearch
                    && jobs[index].Rawcode.Equals(rawcode, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    public bool MeetsUpgradeRequirements(int playerId, string rawcode)
    {
        UpgradeTypeData data = Objects?.GetUpgrade(rawcode);
        if (data == null) return true;
        int level = GetPlayerTechLevel(playerId, JassFourCc.FourCC(rawcode));
        string[] ids = SplitObjectList(UpgradeRequirement(data, level, "Requires"));
        string[] counts = SplitObjectList(UpgradeRequirement(data, level, "Requiresamount"));
        for (int index = 0; index < ids.Length; index++)
        {
            int amount = index < counts.Length && int.TryParse(counts[index], out int parsed)
                ? Math.Max(1, parsed) : 1;
            if (!this.MeetsRequirement(Player(playerId), ids[index], amount)) return false;
        }
        return true;
    }

    static string UpgradeRequirement(UpgradeTypeData data, int currentLevel, string field)
        => data.LevelFields.TryGetValue(new(field, currentLevel + 1), out string value)
            ? value : data.GetString(currentLevel == 0 ? field : field + currentLevel, "");

    public bool IsUnitAvailableForPlayer(int playerId, string rawcode)
    {
        if (string.IsNullOrWhiteSpace(rawcode)) return false;
        return !(Player(playerId).TechMaxAllowed.TryGetValue(JassFourCc.FourCC(rawcode), out int maximum)
            && maximum == 0);
    }

    public void ApplyMeleeHeroLimits(int playerId)
    {
        PlayerState player = Player(playerId);
        player.TechMaxAllowed[JassFourCc.FourCC("HERO")] = MeleeRules.HeroLimit;
        foreach (string hero in MeleeRules.MeleeHeroTypes)
        {
            int typeId = JassFourCc.FourCC(hero);
            int current = player.TechMaxAllowed.GetValueOrDefault(typeId, -1);
            if (current < 0 || current > MeleeRules.HeroTypeLimit)
                player.TechMaxAllowed[typeId] = MeleeRules.HeroTypeLimit;
        }
    }

    bool TryGetHeroLimit(PlayerState player, out int limit)
    {
        bool configured = player.TechMaxAllowed.TryGetValue(JassFourCc.FourCC("HERO"), out limit);
        if (limit < 0) limit = int.MaxValue;
        return configured;
    }

    int MeleeHeroSlotCount(int playerId)
    {
        int count = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (unit == null || unit.Removed || unit.PlayerId != playerId || unit.IsIllusion) continue;
            if (MeleeRules.IsMeleeHeroType(unit.TypeId)) count++;
        }
        foreach (UnitLegacy producer in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (producer == null || producer.Removed || producer.PlayerId != playerId) continue;
            var jobs = producer.GetAbility<RuntimeProductionQueueAbility>()?.Jobs;
            if (jobs == null) continue;
            for (int index = 0; index < jobs.Count; index++)
            {
                if (jobs[index].Kind == RuntimeProductionQueueAbility.JobKind.Revival) continue;
                if (MeleeRules.IsMeleeHeroType(jobs[index].Rawcode)) count++;
            }
        }
        return count;
    }

    bool CanTrainUnitWithinLimit(int playerId, string rawcode, out string error)
    {
        error = null;
        PlayerState player = Player(playerId);
        int typeId = JassFourCc.FourCC(rawcode);
        bool hero = IsHeroUnitId(typeId);
        if (hero && TryGetHeroLimit(player, out int heroLimit)
            && MeleeHeroSlotCount(playerId) >= heroLimit)
        {
            error = $"最多允许 {heroLimit} 名英雄。";
            return false;
        }
        if (!player.TechMaxAllowed.TryGetValue(typeId, out int maximum)) return true;
        int owned = 0, queued = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (unit == null || unit.PlayerId != playerId) continue;
            if (!unit.Removed
                && string.Equals(unit.TypeId, rawcode, StringComparison.OrdinalIgnoreCase))
                owned++;
            var jobs = unit.GetAbility<RuntimeProductionQueueAbility>()?.Jobs;
            if (jobs == null) continue;
            for (int index = 0; index < jobs.Count; index++)
                if (string.Equals(jobs[index].Rawcode, rawcode, StringComparison.OrdinalIgnoreCase))
                    queued++;
        }
        if ((uint)(owned + queued) < (uint)maximum) return true;
        error = maximum == 0 ? "战役中不能生产该单位。" : "已达到该单位的数量上限。";
        return false;
    }

    static bool IsMeleeTownHallTier(string rawcode) => rawcode?.ToLowerInvariant()
        is "hkee" or "hcas" or "ostr" or "ofrt" or "unp1" or "unp2"
            or "etoa" or "etoe";

    public int GetPlayerTechCount(int playerId, int techId, bool specificOnly)
    {
        string rawcode = this.Rawcode(techId);
        if (rawcode == "HERO") return CountCompletedUnits(playerId, unit => unit.IsHero);
        if (Objects?.GetUpgrade(rawcode) != null || Objects?.Get(rawcode) == null)
            return GetPlayerTechLevel(playerId, techId);
        return CountCompletedUnits(playerId, unit =>
            string.Equals(unit.TypeId, rawcode, StringComparison.OrdinalIgnoreCase));
    }

    int CountCompletedUnits(int playerId, Func<UnitLegacy, bool> predicate)
    {
        int count = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (unit == null || unit.Removed || !unit.Alive || unit.PlayerId != playerId) continue;
            if (unit.GetAbility<ConstructionProgress>() != null || !predicate(unit)) continue;
            count++;
        }
        return count;
    }

    public int GetUpgradeGoldCost(int playerId, string rawcode)
    {
        UpgradeTypeData data = Objects?.GetUpgrade(rawcode);
        int level = GetPlayerTechLevel(playerId, JassFourCc.FourCC(rawcode));
        return data == null ? 0 : Math.Max(0, data.GetInt("goldbase", 0, 0, 0)
            + data.GetInt("goldmod", 0, 0, 0) * level);
    }

    public int GetUpgradeWoodCost(int playerId, string rawcode)
    {
        UpgradeTypeData data = Objects?.GetUpgrade(rawcode);
        int level = GetPlayerTechLevel(playerId, JassFourCc.FourCC(rawcode));
        return data == null ? 0 : Math.Max(0, data.GetInt("lumberbase", 0, 0, 0)
            + data.GetInt("lumbermod", 0, 0, 0) * level);
    }

    public bool CanPlayerTrainCommand(int playerId, UnitLegacy producer, string rawcode)
    {
        if (producer?.Alive != true || producer.Removed
            || !this.CanPlayerControl(playerId, producer, true)
            || producer.GetAbility<ConstructionProgress>() != null
            || !this.UnitTrains(producer.TypeId, rawcode))
            return false;
        if (!IsUnitAvailableForPlayer(producer.PlayerId, rawcode)) return false;
        return CanTrainUnitWithinLimit(producer.PlayerId, rawcode, out _);
    }

    public bool IsPlayerResearchCommandVisible(int playerId, string rawcode)
    {
        UpgradeTypeData data = Objects?.GetUpgrade(rawcode);
        if (data == null) return false;
        int typeId = JassFourCc.FourCC(rawcode);
        int maximum = Math.Max(1, data.GetInt("maxlevel", 0, 0, 1));
        if (Player(playerId).TechMaxAllowed.TryGetValue(typeId, out int allowed) && allowed >= 0)
            maximum = Math.Min(maximum, allowed);
        return GetPlayerTechLevel(playerId, typeId) < maximum
            && !HasPlayerResearchReservation(playerId, rawcode);
    }

    public static bool CanReviveHeroes(UnitLegacy producer, War3ObjectData objects) =>
        producer != null && (objects?.Get(producer.TypeId)?.GetInt("Revive", 0) ?? 0) != 0;

    static int NativeHeroBuildTime(int originalTime, int level, War3GameplayConfig config)
    {
        float factor = MathF.Min(CantPathSearchPoint.NativeMultiply(level, config.ReviveTimeFactor),
            config.ReviveMaxTimeFactor);
        float time = CantPathSearchPoint.NativeMultiply(originalTime, factor);
        time = CantPathSearchPoint.NativeMultiply(RuntimeAbilityFactory.ConvertFloatMiniToInt(
            CantPathSearchPoint.NativeDivide(time, 5)), 5);
        return RuntimeAbilityFactory.ConvertFloatMiniToInt(
            MathF.Min(config.HeroMaxReviveTime, MathF.Max(1, time)));
    }

    public bool IssuePlayerReviveHero(int playerId, UnitLegacy altar, int heroSimulationId,
        out string error)
    {
        if (JassHeroAwakeningSystem.CanAwakenHeroes(altar, playerId))
            return this.IssuePlayerAwakenHero(playerId, altar, heroSimulationId, out error);
        error = null;
        if (altar?.Alive != true || altar.Removed || !this.CanPlayerControl(playerId, altar, true)
            || altar.GetAbility<ConstructionProgress>() != null
            || !CanReviveHeroes(altar, Objects))
        {
            error = "必须在自己的祭坛复活英雄。";
            return false;
        }
        playerId = altar.PlayerId;
        UnitLegacy deadHero = World.Units.FirstOrDefault(unit => unit.SimulationId == heroSimulationId);
        Hero hero = deadHero?.GetAbility<Hero>();
        if (deadHero == null || deadHero.IsIllusion || deadHero.PlayerId != playerId
            || hero?.AwaitingRevive != true || hero.Reviving)
        {
            error = "该英雄当前不能复活。";
            return false;
        }
        UnitTypeData data = Objects?.Get(deadHero.TypeId);
        int gold = GameplayConstants.HeroReviveGoldCost(Math.Max(0, data?.GetInt("goldcost", 0) ?? 0),
            hero.HeroLevel, World.GameplayConfig);
        int lumber = GameplayConstants.HeroReviveLumberCost(
            Math.Max(0, data?.GetInt("lumbercost", 0) ?? 0), hero.HeroLevel, World.GameplayConfig);
        if (!TrySpendResources(playerId, gold, lumber))
        {
            error = Player(playerId).States.GetValueOrDefault(1) < gold ? "金币不足。" : "木材不足。";
            return false;
        }
        RuntimeProductionQueueAbility queue = altar.GetAbility<RuntimeProductionQueueAbility>();
        if (queue == null)
        {
            queue = new RuntimeProductionQueueAbility();
            if (!altar.AddAbilityAndInitialize(queue))
            {
                RefundResources(playerId, gold, lumber);
                error = "复活队列已满。";
                return false;
            }
        }
        if (queue.Count >= 7 || !hero.StartRevive(altar, notifyStarted: false))
        {
            RefundResources(playerId, gold, lumber);
            error = "复活队列已满。";
            return false;
        }
        float duration = NativeHeroBuildTime(data?.GetInt("bldtm", 0) ?? 0,
            hero.HeroLevel, World.GameplayConfig);
        var job = new RuntimeProductionQueueAbility.Job(deadHero.TypeId, duration,
            playerId: playerId, refundGold: gold, refundLumber: lumber,
            altar: altar, reviveHero: hero,
            kind: RuntimeProductionQueueAbility.JobKind.Revival);
        if (queue.Enqueue(job)) return true;
        ResolveProductionJob(job, false);
        error = "复活队列已满。";
        return false;
    }

    public bool CancelPlayerTrainingAt(UnitLegacy producer, int index) =>
        producer?.GetAbility<RuntimeProductionQueueAbility>()?.CancelAt(index) == true;

    public bool MeetsPlayerRequirement(int playerId, string rawcode, int amount = 1) =>
        this.MeetsRequirement(Player(playerId), rawcode, amount);

    public bool MeetsPlayerRequirementList(int playerId, string[] requires)
    {
        if (requires == null) return true;
        for (int index = 0; index < requires.Length; index++)
        {
            string required = requires[index];
            if (string.IsNullOrWhiteSpace(required) || required == "_") continue;
            if (!this.MeetsRequirement(Player(playerId), required, 1)) return false;
        }
        return true;
    }

    public bool MeetsPlayerRequirements(int playerId, string rawcode)
    {
        string[] requires = this.UnitRequirements(rawcode);
        if (requires == null || requires.Length == 0) return true;
        for (int index = 0; index < requires.Length; index++)
        {
            string required = requires[index];
            if (string.IsNullOrWhiteSpace(required) || required == "_") continue;
            if (this.MeetsRequirement(Player(playerId), required, 1)) continue;
            return false;
        }
        return true;
    }
}