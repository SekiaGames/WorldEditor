using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

public readonly struct DestructableSeed
{
    public readonly int CreationNumber;
    public readonly string TypeId;
    public readonly Vec2 Position;
    public readonly float Facing;
    public readonly byte LifePercent;
    public readonly bool Alive;

    public DestructableSeed(int CreationNumber, string TypeId, Vec2 Position, float Facing,
        byte LifePercent, bool Alive)
    {
        this.CreationNumber = CreationNumber;
        this.TypeId = TypeId;
        this.Position = Position;
        this.Facing = Facing;
        this.LifePercent = LifePercent;
        this.Alive = Alive;
    }
}


public sealed partial class JassGameNatives
{
    readonly Dictionary<int, (string Animation, int Version, bool Random, float StartedMs)>
        _destructableAnimations = new();

    public event Action<int> DestructableAnimationChanged;
    public event Action<int> DestructableLifeChanged;
    public event Action<int> DestructableDied;

    int _destructableVersion;

    public int DestructableVersion => _destructableVersion;
    public IReadOnlyList<DestructableRef> DestructableRefs => War3DestructableOps.All(World);

    public void InitializeDestructables(IEnumerable<DestructableSeed> seeds)
    {
        War3DestructableOps.Clear(World);
        if (seeds != null)
        {
            foreach (DestructableSeed seed in seeds)
            {
                if (seed.CreationNumber < 0 || War3DestructableOps.Find(World, seed.CreationNumber) != null)
                    continue;
                DestructableTypeData data = Objects?.GetDestructable(seed.TypeId);
                if (data == null) continue;
                float maxLife = Math.Max(1f, data.GetInt("hp", 0, 0, 1));
                float life = seed.Alive
                    ? maxLife * Math.Clamp((int)seed.LifePercent, 0, 100) / 100f : 0f;
                DestructableRef reference = War3DestructableOps.Create(World, seed.CreationNumber);
                reference.CreationNumber = seed.CreationNumber;
                reference.TypeId = JassFourCc.FourCC(seed.TypeId);
                reference.TypeCode = seed.TypeId;
                reference.Name = data.GetString("Name", seed.TypeId);
                reference.Position = seed.Position;
                reference.Facing = seed.Facing;
                reference.Life = life;
                reference.MaxLife = maxLife;
                reference.DeathProcessed = life <= 0f;
                reference.TargType = data.GetString("targType", "");
            }
        }
        MarkDestructablesChanged();
    }

    public DestructableRef FindDestructable(int creationNumber) =>
        War3DestructableOps.Find(World, creationNumber);

    public bool DamageDestructable(int creationNumber, float amount)
    {
        DestructableRef reference = FindDestructable(creationNumber);
        if (reference == null || reference.Removed || reference.Invulnerable
            || reference.Life <= 0f || amount <= 0f) return false;
        reference.Life = Math.Max(0f, reference.Life - amount);
        if (reference.Life <= 0f) KillReference(reference);
        else DestructableLifeChanged?.Invoke(creationNumber);
        return true;
    }

    public bool ConsumeDestructable(int creationNumber)
    {
        DestructableRef reference = FindDestructable(creationNumber);
        if (reference == null || reference.Removed || reference.Life <= 0f) return false;
        reference.Life = 0f;
        KillReference(reference);
        return true;
    }

    void KillReference(DestructableRef reference)
    {
        bool alreadyDead = reference.DeathProcessed;
        reference.Life = 0f;
        reference.DeathProcessed = true;
        DestructableLifeChanged?.Invoke(reference.CreationNumber);
        if (!alreadyDead) DestructableDied?.Invoke(reference.CreationNumber);
    }

    void MarkDestructablesChanged() => _destructableVersion++;

    public void SetDestructableAnimationState(int creationNumber, string animation, bool random)
    {
        if (creationNumber < 0) return;
        var previous = _destructableAnimations.GetValueOrDefault(creationNumber);
        _destructableAnimations[creationNumber] =
            (animation ?? "", previous.Version + 1, random, (World?.Now ?? 0f) * 1000f);
        NotifyDestructableAnimationChanged(creationNumber);
    }

    internal void NotifyDestructableAnimationChanged(int creationNumber) =>
        DestructableAnimationChanged?.Invoke(creationNumber);

    public float GetDestructableAnimationStartedMs(int creationNumber) =>
        _destructableAnimations.TryGetValue(creationNumber, out var state) ? state.StartedMs : 0f;

    public float GetDestructableAnimationElapsedMs(int creationNumber) =>
        Math.Max(0f, (World?.Now ?? 0f) * 1000f - GetDestructableAnimationStartedMs(creationNumber));

    public bool GetDoodadAnimationRandom(int creationNumber) =>
        _destructableAnimations.TryGetValue(creationNumber, out var state) && state.Random;

    public int GetDestructableTypeId(int id) => FindDestructable(id)?.TypeId ?? 0;

    public float GetDestructableX(int id) => FindDestructable(id)?.Position.X ?? 0f;

    public float GetDestructableY(int id) => FindDestructable(id)?.Position.Y ?? 0f;

    public float GetDestructableLife(int id) => FindDestructable(id)?.Life ?? 0f;

    public void SetDestructableLife(int id, float life)
    {
        DestructableRef reference = FindDestructable(id);
        if (reference == null) return;
        if (life <= 0f) KillReference(reference);
        else
        {
            reference.Life = Math.Min(life, reference.MaxLife);
            reference.DeathProcessed = false;
            DestructableLifeChanged?.Invoke(id);
        }
    }

    public float GetDestructableMaxLife(int id) => FindDestructable(id)?.MaxLife ?? 0f;

    public void SetDestructableMaxLife(int id, float maxLife)
    {
        DestructableRef reference = FindDestructable(id);
        if (reference == null) return;
        reference.MaxLife = Math.Max(1f, maxLife);
        reference.Life = Math.Min(reference.Life, reference.MaxLife);
    }

    public void DestructableRestoreLife(int id, float life, bool birth) => SetDestructableLife(id, life);

    public string GetDestructableName(int id) => FindDestructable(id)?.Name ?? "";

    public bool IsDestructableInvulnerable(int id) =>
        FindDestructable(id)?.Invulnerable == true;

    public void SetDestructableInvulnerable(int id, bool value)
    {
        DestructableRef reference = FindDestructable(id);
        if (reference == null) return;
        reference.Invulnerable = value;
    }

    public void KillDestructable(int id)
    {
        DestructableRef reference = FindDestructable(id);
        if (reference != null) KillReference(reference);
    }

    public bool IsDestructableBlighted(int id)
    {
        DestructableRef reference = FindDestructable(id);
        return reference != null && reference.Blighted;
    }

    public DestructableRef GetDestructableByCreationNumber(int creationNumber)
    {
        DestructableRef reference = FindDestructable(creationNumber);
        if (reference == null || reference.Removed) return null;
        if (string.IsNullOrEmpty(reference.TargType) && Objects?.GetDestructable(reference.TypeCode) is { } data)
            reference.TargType = data.GetString("targType", "");
        return reference;
    }

    public bool TreeAlive(int treeId) =>
        FindDestructable(treeId) is { Removed: false, Life: > 0f };

    public Vec2 TreePosition(int treeId) => FindDestructable(treeId)?.Position ?? default;

    public string TreeTypeCode(int treeId) => FindDestructable(treeId)?.TypeCode ?? "";

    public float TreeRadius(int treeId) => FindDestructable(treeId)?.Radius ?? 0f;

    public bool TryNearestTree(Vec2 from, out int treeId, out Vec2 position)
    {
        treeId = -1;
        position = from;
        DestructableRef best = null;
        float bestDistance = float.MaxValue;
        foreach (DestructableRef candidate in War3DestructableOps.All(World))
        {
            if (candidate == null || candidate.Removed || candidate.Life <= 0f) continue;
            if (candidate.Invulnerable) continue;
            float dx = candidate.Position.X - from.X;
            float dy = candidate.Position.Y - from.Y;
            float distance = dx * dx + dy * dy;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = candidate;
        }
        if (best == null) return false;
        treeId = best.CreationNumber;
        position = best.Position;
        return true;
    }

    public int ChopTree(UnitLegacy worker, int treeId, int amount)
    {
        if (amount <= 0) return 0;
        DestructableRef target = FindDestructable(treeId);
        if (target == null || target.Removed || target.Life <= 0f) return 0;
        if (worker != null && this.LookupUnitTypeRace(worker) == 3) target.Blighted = true;
        float before = target.Life;
        if (!DamageDestructable(treeId, amount)) return 0;
        SetDestructableAnimationState(treeId, "hit", false);
        return (int)Math.Min(amount, before);
    }

    public bool CanAttackDestructable(UnitLegacy source, DestructableRef target)
    {
        if (source?.Alive != true || source.Attack == null || target == null
            || target.Removed || target.Invulnerable || target.Life <= 0f) return false;
        foreach (Weapon weapon in source.WeaponList)
            if (CanWeaponAttackDestructable(source, weapon, target)) return true;
        return false;
    }

    bool CanWeaponAttackDestructable(UnitLegacy source, Weapon weapon, DestructableRef target)
    {
        if (!weapon.IsEnabledFor(source)) return false;
        string targetType = DestructableTargType(target);
        if (targetType.Contains("tree", StringComparison.OrdinalIgnoreCase))
            return weapon.CanTargetTrees;
        TargetFlags type = RuntimeConfigCache.ReadTargets(targetType)
            & (TargetFlags.Bridge | TargetFlags.Decoration | TargetFlags.Debris | TargetFlags.Wall);
        return type == TargetFlags.None || (weapon.Targets & type) != 0;
    }

    string DestructableTargType(DestructableRef target)
    {
        if (!string.IsNullOrEmpty(target.TargType)) return target.TargType;
        target.TargType = Objects?.GetDestructable(target.TypeCode)?.GetString("targType", "") ?? "";
        return target.TargType;
    }

    public bool IssuePlayerCastDestructable(UnitLegacy unit, string rawcode, int creationNumber,
        bool queued = false)
    {
        if (unit?.Alive != true) return false;
        DestructableRef target = GetDestructableByCreationNumber(creationNumber);
        if (target == null || target.Removed || target.Life <= 0) return false;
        Ability ability = unit.GetAbility(rawcode);
        if (ability == null || ability.IsPassive
            || !ability.CheckCanTargetDestructable(target, target.Position)
            || !ability.CheckCanUse(null, target.Position)) return false;
        var order = new CastOrder
        {
            Ability = ability,
            DestructableTarget = target,
            Point = target.Position,
            EventTargetKind = EventTargetKind.Destructable,
        };
        if (queued) unit.Issue(order, true);
        else unit.ForceIssue(order);
        return queued || ReferenceEquals(unit.Current, order);
    }

    internal bool IsTree(DestructableRef destructable)
    {
        if (destructable == null) return false;
        DestructableTypeData data = Objects?.GetDestructable(destructable.TypeCode);
        string targetType = data?.GetString("targType", destructable.TargType ?? "") ?? "";
        string category = data?.GetString("category", "") ?? "";
        return targetType.Contains("tree", StringComparison.OrdinalIgnoreCase)
            || category.Equals("T", StringComparison.OrdinalIgnoreCase);
    }

    public void DestroyTreesInRange(Vec2 center, float radius)
    {
        float range = Math.Max(0f, radius);
        foreach (DestructableRef tree in War3DestructableOps.All(World))
        {
            if (tree.Removed || tree.Life <= 0f || tree.Invulnerable) continue;
            if (!IsTree(tree) || Vec2.Dist(tree.Position, center) > range) continue;
            KillReference(tree);
        }
    }

    public void DamageTreesInRange(Vec2 center, float radius, float damage)
    {
        if (damage <= 0f) return;
        float range = Math.Max(0f, radius);
        foreach (DestructableRef tree in War3DestructableOps.All(World))
        {
            if (tree.Removed || tree.Life <= 0f || tree.Invulnerable) continue;
            if (!IsTree(tree) || Vec2.Dist(tree.Position, center) > range) continue;
            DamageDestructable(tree.CreationNumber, damage);
        }
    }

    public void DamageDestructablesInRange(Vec2 center, float radius, float damage)
    {
        if (damage <= 0f) return;
        float range = Math.Max(0f, radius);
        foreach (DestructableRef destructable in War3DestructableOps.All(World))
        {
            if (destructable.Removed || destructable.Life <= 0f || destructable.Invulnerable) continue;
            if (Vec2.Dist(destructable.Position, center) > range) continue;
            DamageDestructable(destructable.CreationNumber, damage);
        }
    }

    public Action PrepareDestructableDamageRings(Vec2 center, float innerRadius, float innerDamage,
        float outerRadius, float outerDamage, TargetFlags targets)
    {
        var hits = new List<(DestructableRef Widget, float Distance)>();
        foreach (DestructableRef destructable in War3DestructableOps.All(World))
        {
            if (destructable.Removed || destructable.Life <= 0f || destructable.Invulnerable) continue;
            float distance = Vec2.Dist(destructable.Position, center);
            if (distance > outerRadius) continue;
            string targetType = destructable.TargType;
            if (string.IsNullOrEmpty(targetType))
                targetType = Objects?.GetDestructable(destructable.TypeCode)?.GetString("targType", "") ?? "";
            if ((NativeTargetMask.Decode(NativeTargetMask.Parse(targetType)) & targets) == 0) continue;
            hits.Add((destructable, distance));
        }
        return () =>
        {
            foreach ((DestructableRef widget, float distance) in hits)
            {
                if (widget.Removed || widget.Life <= 0f || widget.Invulnerable) continue;
                DamageDestructable(widget.CreationNumber,
                    distance <= innerRadius ? innerDamage : outerDamage);
            }
        };
    }

    public bool ConsumeTree(object target, Action granted)
    {
        int creationNumber = target switch
        {
            DestructableRef reference => reference.CreationNumber,
            ET.War3RallyTreeWidget tree => tree.CreationNumber,
            _ => -1,
        };
        if (creationNumber < 0) return false;
        if (!ConsumeDestructable(creationNumber)) return false;
        granted?.Invoke();
        return true;
    }

    public IReadOnlyList<Vec2> ConsumeTreesInRange(Vec2 center, float radius, int maximum)
    {
        if (maximum <= 0) return Array.Empty<Vec2>();
        float range = Math.Max(0f, radius);
        var trees = new List<DestructableRef>();
        foreach (DestructableRef tree in War3DestructableOps.All(World))
        {
            if (tree.Removed || tree.Life <= 0f || tree.Invulnerable) continue;
            if (!IsTree(tree) || Vec2.Dist(tree.Position, center) > range) continue;
            trees.Add(tree);
        }
        trees.Sort((left, right) =>
        {
            int order = Vec2.Dist(left.Position, center).CompareTo(Vec2.Dist(right.Position, center));
            return order != 0 ? order : left.CreationNumber.CompareTo(right.CreationNumber);
        });
        if (trees.Count > maximum) trees.RemoveRange(maximum, trees.Count - maximum);
        var positions = new List<Vec2>(trees.Count);
        foreach (DestructableRef tree in trees)
        {
            positions.Add(tree.Position);
            KillReference(tree);
        }
        return positions;
    }

    int NextDestructableCreationNumber()
    {
        int next = 0;
        foreach (int id in War3DestructableOps.All(World).Select(tree => tree.CreationNumber))
            if (id >= next) next = id + 1;
        return next;
    }

    public JassGameNatives.DestructableRef CreateVolcanoDestructableHandle(string rawcode, Vec2 position)
    {
        if (string.IsNullOrWhiteSpace(rawcode)
            || Objects?.GetDestructable(rawcode) is not { } data) return null;
        int creationNumber = NextDestructableCreationNumber();
        float maxLife = Math.Max(1f, data.GetInt("hp", 0, 0, 1));
        DestructableRef volcano = War3DestructableOps.Create(World, creationNumber);
        volcano.CreationNumber = creationNumber;
        volcano.TypeId = JassFourCc.FourCC(rawcode);
        volcano.TypeCode = rawcode;
        volcano.Name = data.GetString("Name", rawcode);
        volcano.Position = position;
        volcano.Facing = 0f;
        volcano.Life = maxLife;
        volcano.MaxLife = maxLife;
        volcano.Invulnerable = true;
        volcano.TargType = data.GetString("targType", "");
        MarkDestructablesChanged();
        return volcano;
    }

    public void RemoveVolcanoDestructable(JassGameNatives.DestructableRef volcano)
    {
        if (volcano == null || volcano.Removed || volcano.DeathProcessed) return;
        volcano.Invulnerable = false;
        KillReference(volcano);
    }
}
