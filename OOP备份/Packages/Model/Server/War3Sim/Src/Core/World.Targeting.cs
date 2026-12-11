using System;
using System.Collections.Generic;
using System.Linq;
using ET.StandalonePathing.Orders;
using ET.StandalonePathing.Sim;

namespace ET.OpenWC3;



public sealed partial class World
{
    internal UnitLegacy CantPathRecoveryTarget(UnitLegacy source,UnitLegacy previous)
    {
        // Census 661060: radius 500, option17 excludes the owner's mask,
        // option15 excludes the cached Atka target. No common combat score.
        var candidates=RentUnitList();
        try
        {
            CollectNearbyUnits(source.Pos,NativeCantPathRecovery.SearchRadius+MaximumSpatialCollisionSize,candidates);
            UnitLegacy best=null;float distance=float.MaxValue;
            foreach(var candidate in candidates)
            {
                if(ReferenceEquals(candidate,previous)||candidate.PlayerId==source.PlayerId
                    ||candidate.Removed||!candidate.Alive||candidate.Hidden||candidate.Untargetable
                    ||candidate.TransportUnit!=null||candidate.State.Sleeping||candidate.IsCritter)continue;
                if(!ET.StandalonePathing.Combat.NativeAcquisitionGeometry.Contains(
                    new(source.Pos.X/32f,source.Pos.Y/32f),new(candidate.Pos.X/32f,candidate.Pos.Y/32f),
                    source.CollisionSize/32f,candidate.CollisionSize/32f,NativeCantPathRecovery.SearchRadius,0,true))continue;
                float squared=NativeCantPathRecovery.DistanceSquared(source.Pos,candidate.Pos);
                if(squared<distance){best=candidate;distance=squared;}
            }
            return best;
        }
        finally {ReturnUnitList(candidates);}
    }

    static float DistanceSquared(Vec2 a,Vec2 b)
    {
        float dx=a.X-b.X,dy=a.Y-b.Y;
        return dx*dx+dy*dy;
    }

    // 网格直出快照列表: Immolation/站桩/引导 AoE 等 per-tick 调用方不再全表扫描,
    // 返回独立快照, 调用方在循环内杀伤/移除单位也安全。
    //
    // ★ 报告 B11: 本方法此前是 `new List<UnitLegacy>(16)` 裸分配, 而**同一文件**的兄弟
    //   方法 NearestAttackableEnemy(:33)/NearestAutoAttackableEnemy(:63)/
    //   NearestEnemy(:148) 全部走 RentUnitList/ReturnUnitList 池。属局部遗漏。
    //   本方法在持续战斗下每 0.5~1s 就被调用(献祭/旋风/血暴/法球命中/溅射),
    //   每次一个 List ⇒ 战斗期稳定制造 GC 压力。
    //
    // 语义保持: 返回的是**独立快照**, 调用方在遍历中杀单位安全。
    // 调用方改造时必须成对使用 RentEnemiesInRange/ReturnEnemiesInRange;
    // 不方便成对(例如把结果传给 LINQ 延迟枚举)时保留 EnemiesInRange 原实现。
    public List<UnitLegacy> EnemiesInRange(UnitLegacy u, Vec2 center, float radius)
    {
        List<UnitLegacy> results = new(16);
        CollectNearbyUnits(center, radius, results);
        int write = 0;
        for (int i = 0; i < results.Count; i++)
        {
            UnitLegacy x = results[i];
            if (x.Alive && this.AreEnemies(u, x) && Vec2.Dist(x.Pos, center) <= radius)
                results[write++] = x;
        }
        if (write < results.Count) results.RemoveRange(write, results.Count - write);
        return results;
    }

    /// <summary>
    /// 池化版 <see cref="EnemiesInRange"/>。**必须**与
    /// <see cref="ReturnEnemiesInRange"/> 成对使用(建议 try/finally)。
    ///
    /// <para>⚠️ 归还之前不得让结果逃逸: 归还后列表会被 Clear 并可能立刻被下一次
    /// 租借复用, 继续持有它会读到别的查询结果。返回的仍是快照语义 ——
    /// 遍历过程中杀单位不会让本列表失效, 因为它已与空间哈希脱钩。</para>
    /// </summary>
    public List<UnitLegacy> RentEnemiesInRange(UnitLegacy u, Vec2 center, float radius)
    {
        List<UnitLegacy> results = RentUnitList();
        CollectNearbyUnits(center, radius, results);
        int write = 0;
        for (int i = 0; i < results.Count; i++)
        {
            UnitLegacy x = results[i];
            if (x.Alive && this.AreEnemies(u, x) && Vec2.Dist(x.Pos, center) <= radius)
                results[write++] = x;
        }
        if (write < results.Count) results.RemoveRange(write, results.Count - write);
        return results;
    }

    /// <summary>归还 <see cref="RentEnemiesInRange"/> 租到的列表。</summary>
    public void ReturnEnemiesInRange(List<UnitLegacy> list) => ReturnUnitList(list);

    // Spell damage dispatch 6b19e0 -> 6af6c0 -> 03e260 counts the target's
    // collision radius, rather than requiring its center inside the area.
    // Candidate collection must not prefilter relations before the object mask.
    public List<UnitLegacy> RentSpellTargetsInRange(UnitLegacy source, Vec2 center, float radius,
        TargetFlags rules, bool useHeroSpellRules = false, bool ignoreVisibility = false)
    {
        List<UnitLegacy> results = RentUnitList();
        // Native squared-distance tolerance can accept a point just outside
        // the exact boundary (at radius zero, up to sqrt(.001)*32).
        CollectNearbyUnits(center, Math.Max(0, radius) + MaximumSpatialCollisionSize + 2f, results);
        int write = 0;
        for (int i = 0; i < results.Count; i++)
        {
            UnitLegacy target = results[i];
            if (!target.CanBeTargetedBy(source, rules, ignoreVisibility: ignoreVisibility,
                    useHeroSpellRules: useHeroSpellRules)) continue;
            float reach = CantPathSearchPoint.NativeAdd(
                CTaskPoint.ScaleWorldScalar(radius), CTaskPoint.ScaleWorldScalar(target.CollisionSize));
            float dx = CantPathSearchPoint.NativeAdd(CTaskPoint.ScaleWorldScalar(center.X),
                -CTaskPoint.ScaleWorldScalar(target.Pos.X));
            float dy = CantPathSearchPoint.NativeAdd(CTaskPoint.ScaleWorldScalar(center.Y),
                -CTaskPoint.ScaleWorldScalar(target.Pos.Y));
            float reachSq = CantPathSearchPoint.NativeMultiply(reach, reach);
            float distanceSq = CantPathSearchPoint.NativeAdd(
                CantPathSearchPoint.NativeMultiply(dx, dx), CantPathSearchPoint.NativeMultiply(dy, dy));
            if (reachSq > distanceSq || MathF.Abs(
                CantPathSearchPoint.NativeAdd(distanceSq, -reachSq)) < .001f)
                results[write++] = target;
        }
        if (write < results.Count) results.RemoveRange(write, results.Count - write);
        return results;
    }

    public UnitLegacy NearestAttackableEnemy(UnitLegacy u, Vec2 center, float radius, HashSet<UnitLegacy> exclude = null)
    {
        UnitLegacy best=null;
        float bestDistance=float.MaxValue;
        float radiusSquared=radius*radius;
        List<UnitLegacy> candidates=RentUnitList();
        CollectNearbyUnits(center,radius,candidates);
        for(int i=0;i<candidates.Count;i++)
        {
            UnitLegacy candidate=candidates[i];
            if(!candidate.Alive||DistanceSquared(candidate.Pos,center)>radiusSquared
                ||!this.AreEnemies(u,candidate)||exclude?.Contains(candidate)==true
                ||!u.SelectWeapon(candidate).Present)continue;
            float distance=Vec2.Dist(candidate.Pos,center);
            if(distance>bestDistance||distance==bestDistance&&best!=null
                &&candidate.SimulationId>=best.SimulationId)continue;
            best=candidate;
            bestDistance=distance;
        }
        ReturnUnitList(candidates);
        return best;
    }

    public UnitLegacy NearestAutoAttackableEnemy(UnitLegacy unit, Vec2 center, float radius,
        HashSet<UnitLegacy> exclude = null, bool requireWeaponRange = false, bool retainInstalled = false)
    {
        UnitLegacy best=null;
        float bestDistance=0;
        ulong bestScore=0;
        UnitLegacy installed=CombatTarget(unit);
        if (retainInstalled && installed != null && installed.Alive && !installed.Removed
            && exclude?.Contains(installed) != true && unit.CanAutoAttackTarget(installed)
            && (!requireWeaponRange || unit.IsInAttackRange(installed)))
        {
            best = installed;
            bestScore = CommonTargetScore(unit, installed, installed);
            if (bestScore == 0) best = null;
            bestDistance = Vec2.Dist(unit.Pos, installed.Pos);
        }
        List<UnitLegacy> candidates=RentUnitList();
        CollectNearbyUnits(center,radius+unit.CollisionSize+MaximumSpatialCollisionSize,candidates);
        for(int i=0;i<candidates.Count;i++)
        {
            UnitLegacy candidate=candidates[i];
            if(!candidate.Alive||candidate.Removed
                ||!ET.StandalonePathing.Combat.NativeAcquisitionGeometry.Contains(
                    new(center.X/32f,center.Y/32f),new(candidate.Pos.X/32f,candidate.Pos.Y/32f),
                    unit.CollisionSize/32f,candidate.CollisionSize/32f,radius,0,true)
                ||!this.AreEnemies(unit,candidate)||exclude?.Contains(candidate)==true
                ||!unit.CanAutoAttackKnownEnemy(candidate))continue;
            if(requireWeaponRange)
            {
                Weapon weapon=unit.SelectWeapon(candidate);
                if (!unit.IsInAttackRange(candidate, weapon)) continue;
            }
            float distance=Vec2.Dist(candidate.Pos,unit.Pos);
            ulong score=CommonTargetScore(unit,candidate,installed);
            if (score == 0 || best != null && (score < bestScore
                || score == bestScore && distance >= bestDistance)) continue;
            best=candidate;
            bestDistance=distance;
            bestScore=score;
        }
        ReturnUnitList(candidates);
        return best;
    }

    // 47ff50 resolves the ability's installed handle, including hold-position
    // combat. Order wrappers are not the owner of that target identity.
    static UnitLegacy CombatTarget(UnitLegacy unit) => unit?.Attack?.EngagedTarget;

    internal ulong CommonTargetScore(UnitLegacy source,UnitLegacy target,UnitLegacy installed)
    {
        bool ready=false;
        // 47ff50 -> 478460 checks the ability disable counter (+3c) and
        // enabled weapon bits (+20 & 180000), not its swing phase. Treating
        // windup as unavailable drops the installed target's threat score on
        // every swing and makes staggered surrounding attackers steal it.
        if(target.Attack is { IsDisabled: false } && !target.Disarmed && !target.Ethereal)
            foreach(Weapon candidate in target.Weapons.Weapons)
                if(candidate.IsEnabledFor(target)){ready=true;break;}
        UnitLegacy victim=ready?CombatTarget(target):null;
        int relation=victim==null?0:ReferenceEquals(victim,source)?1
            :this.SharedSpellsQuery(source,victim)?2:this.AreEnemies(source,victim)?3:4;
        Weapon weapon=source.SelectWeapon(target);
        if (!weapon.Present) return 0;
        uint baseHigh = 0x03800000;
        if (weapon.NativeWeaponType is 3 or 8 && !TryArtilleryTargetScore(source, target, weapon, out baseHigh)) return 0;
        bool inRange=weapon.Present && source.IsWithinCombatRange(target, weapon.EffectiveRange);
        // 4802d4 -> 66eb20 also admits contact with the target's presence record.
        bool presenceContact = !inRange && HasCombatPresenceContact(source, target);
        // 48018a: installed minimum-range attackers retain the no-victim bit.
        // The other 470b80 path queries ability+188 (vanilla implementations
        // all return zero); do not invent a permanent global threat flag.
        bool specialNoTarget = ready && victim == null && ReferenceEquals(installed, target)
            && target.WeaponList.Any(candidate => candidate.MinimumRange > 0);
        ulong score=NativeCommonTargetScore.Evaluate(new(
            target.CanPursueCombatTarget,source.MovementType==MovementType.Fly && !source.Snared
                &&target.MovementType==MovementType.Fly && !target.Snared,
            target.DefenseType==DefenseType.Fort,ready,relation,specialNoTarget,
            ready&&!target.Is(Classification.Peon)&&target.SelectWeapon(source).Present,inRange,presenceContact,
            ReferenceEquals(installed,target)), baseHigh);
        // 4801ad..4801cc: neutral owners below level 7 clear this relation bit.
        // This is shared scoring, not the remaining computer-only ability tail.
        if(source.PlayerId>=12 && source.TypeLevel<7)score&=~(0x200000UL<<32);
        if (this.ComputerPlayerQuery(source.PlayerId))
            score = NativeComputerTargetScore.Evaluate(score, ComputerScoreInputs(source, target, victim, weapon));
        return score;
    }

    bool TryArtilleryTargetScore(UnitLegacy source, UnitLegacy target, Weapon weapon, out uint baseHigh)
    {
        baseHigh = 0x03800000;
        TargetFlags flags = TargetRules.Normalize(weapon.SpillTargets);
        if ((flags & (TargetFlags.Player | TargetFlags.Ally)) == 0) return true;
        int friends = 0, enemies = 0;
        float radius = weapon.SplashFullRadius;
        var candidates = RentUnitList();
        try
        {
            CollectNearbyUnits(target.Pos, radius + MaximumSpatialCollisionSize, candidates);
            foreach (UnitLegacy candidate in candidates)
            {
                if (!candidate.Alive || candidate.Removed || candidate.Hidden
                    || (flags & TargetRules.ShapeOf(candidate)) == 0
                    || !ET.StandalonePathing.Combat.NativeAcquisitionGeometry.Contains(
                        new(target.Pos.X / 32f, target.Pos.Y / 32f), new(candidate.Pos.X / 32f, candidate.Pos.Y / 32f),
                        0, candidate.CollisionSize / 32f, radius, 0, true)) continue;
                if (this.SharedSpellsQuery(source, candidate)) friends++;
                else if (this.AreEnemies(source, candidate) && !candidate.Invulnerable) enemies++;
            }
        }
        finally { ReturnUnitList(candidates); }
        return NativeArtilleryTargetScore.TryEvaluate(friends, enemies, out baseHigh);
    }

    NativeComputerTargetScore.Inputs ComputerScoreInputs(UnitLegacy source, UnitLegacy target, UnitLegacy victim, Weapon weapon)
    {
        bool Has(UnitLegacy unit, string rawcode)
        {
            var abilities = unit.Abilities.Items;
            for (int i = 0; i < abilities.Count; i++)
            {
                Ability ability = abilities[i];
                if (!ability.IsRuntimeLocked && ability.Level > 0 && ability.Rawcode == rawcode) return true;
            }
            return false;
        }
        bool peon = target.Is(Classification.Peon);
        bool alliedVictim = victim != null && this.SharedSpellsQuery(source, victim);
        Weapon victimWeapon = victim == null ? default : target.SelectWeapon(victim);
        Ability revive = target.GetAbility("Arev");
        bool inRange = weapon.Present && source.IsWithinCombatRange(target, weapon.EffectiveRange)
            || HasCombatPresenceContact(source, target);
        return new NativeComputerTargetScore.Inputs
        {
            Mode = this.CombatDifficultyQuery(source.PlayerId), Easy = this.EasyComputerQuery(source.PlayerId),
            Campaign = source.AiOrNull == null || (source.AiOrNull.Value.ComputerHarvestFlags & 0x40) == 0,
            NeutralLowLevel = source.PlayerId >= 12 && source.TypeLevel < 7,
            Mobile = target.CanPursueCombatTarget, TypeId = target.TypeId, Mana = target.Mana,
            ReviveReady = revive != null && !revive.IsRuntimeLocked && revive.Level > 0
                && revive.CheckCanUse(null, target.Pos),
            HasTransport = Has(target, "ATrn"), AlliedVictim = alliedVictim,
            HeroVictim = victim?.IsHero == true && !victim.IsIllusion,
            SiegeAgainstFort = victim?.DefenseType == DefenseType.Fort && victimWeapon.Present && victimWeapon.AttackType == AttackType.Siege,
            AcquisitionSuppressed = target.State.Sleeping || target.IsCritter, EtherealBuff = Has(target, "BEer"),
            EnsnareBuff = Has(target, "Bens"), OwnerPoison = Has(source, "Apoi"), PoisonBuff = Has(target, "Bpoi"),
            Peon = peon, Working = peon && ((target.AiOrNull?.ComputerHarvestFlags ?? 0) & 3) != 0,
            DamageRatio = !weapon.Present ? 0 : GameplayConfig
                .DamageBonus(weapon.AttackType, target.DefenseType),
            Hero = target.IsHero, Summoned = target.Is(Classification.Summoned), Illusion = target.IsIllusion,
            InRange = inRange, Near = ET.StandalonePathing.Combat.TargetRange.Contains(
                new(source.Pos.X / 32f, source.Pos.Y / 32f), new(target.Pos.X / 32f, target.Pos.Y / 32f),
                source.CollisionSize / 32f, target.CollisionSize / 32f, 150),
            TargetHeroes = !this.ComputerAiContextQuery(source.PlayerId) || source.AiOrNull?.ComputerTargetHeroes == true,
            BuildingThreat = target.IsBuilding && target.GetAbility<ConstructionProgress>() != null && target.Attack != null,
            Life = target.Life, PlayerId = target.PlayerId, Level = target.TypeLevel,
            OwnerHasMover = source.CanMove, Flying = target.MovementType == MovementType.Fly && !target.Snared,
            Faster = source.MoveSpeed > target.MoveSpeed,
        };
    }

    internal bool HasCombatPresenceContact(UnitLegacy source, UnitLegacy target)
    {
        if (PathingMap == null || !source.PathingEnabled || !target.PathingEnabled) return false;
        // 1126f0 radius bands choose the square ring scanned by 0f4ef0.
        // 66eb20 resolves target+34's record, then 03bad0 -> 1126f0
        // performs an identity query (0f4ef0), not the blocking scan 0f5100.
        // Buildings use their PathTex record, rather than their collision circle.
        float radius = source.CollisionSize / 32f;
        int ring = radius < .5f ? 1 : radius < 1.5f ? 2 : 3;
        int span = radius < .5f ? 3 : radius < 1 ? 4 : radius < 1.5f ? 5 : 6;
        return PathingMap.HarvestTargetRecordInRing(PathingMap.CellX(source.Pos.X), PathingMap.CellY(source.Pos.Y),
            ring, span, null, target,target.PathingOverlayHandle);
    }

    public UnitLegacy NearestAttackMoveTarget(UnitLegacy unit, HashSet<UnitLegacy> exclude = null)
        => NearestAutoAttackableEnemy(unit, unit.Pos,
            AutomaticAcquisitionRange(unit), exclude);

    // 当前目标失效或追击确认不可达后，使用与空闲索敌相同的重新评估顺序。
    public UnitLegacy PreferredAutoAttackTarget(UnitLegacy unit, HashSet<UnitLegacy> exclude = null)
        => NearestAutoAttackableEnemy(unit, unit.Pos,
            AutomaticAcquisitionRange(unit), exclude);

    // 47b720: an immobile owner cannot acquire beyond its enabled weapon reach.
    internal float AutomaticAcquisitionRange(UnitLegacy unit)
    {
        float acquire=unit.AcquisitionRange;
        if(unit.CanPursueCombatTarget)return acquire;
        return MathF.Min(acquire,MaximumAttackRange(unit));
    }

    internal float MaximumAttackRange(UnitLegacy unit)
    {
        float reach = 0;
        foreach (Weapon weapon in unit.Weapons.Weapons)
            if (weapon.IsEnabledFor(unit)) reach = MathF.Max(reach, weapon.EffectiveRange);
        return reach;
    }

    public UnitLegacy NearestEnemy(UnitLegacy u, Vec2 center, float radius, HashSet<UnitLegacy> exclude = null)
    {
        UnitLegacy best=null;
        float bestDistance=float.MaxValue;
        float radiusSquared=radius*radius;
        List<UnitLegacy> candidates=RentUnitList();
        CollectNearbyUnits(center,radius,candidates);
        for(int i=0;i<candidates.Count;i++)
        {
            UnitLegacy candidate=candidates[i];
            if(!candidate.Alive||DistanceSquared(candidate.Pos,center)>radiusSquared
                ||!this.AreEnemies(u,candidate)||exclude?.Contains(candidate)==true)continue;
            float distance=Vec2.Dist(candidate.Pos,center);
            if(distance>bestDistance||distance==bestDistance&&best!=null
                &&candidate.SimulationId>=best.SimulationId)continue;
            best=candidate;
            bestDistance=distance;
        }
        ReturnUnitList(candidates);
        return best;
    }

}
