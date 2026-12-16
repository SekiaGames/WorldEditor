using System;
namespace ET.OpenWC3;

// 门面属性(转发到组件, 保持外部 API 不变)


public sealed partial class UnitLegacy
{
    // Inventory aliases (including Night Elf Aien) use the AInv base ability.
    // Possessing a hero component alone does not supply an inventory ability.
    public bool HasUsableInventory
    {
        get
        {
            // 每 tick 物品拾取判定走这里, 避免 LINQ 闭包+枚举器装箱
            var abilities=Abilities.Items;
            for(int i=0;i<abilities.Count;i++)
            {
                Ability ability=abilities[i];
                if(ability.IsDisabled)continue;
                if(string.Equals(
                    (ability.ObjectData.GetString("code",ability.ObjectData.BaseId)??ability.Rawcode)?.Trim(),
                    "AInv",StringComparison.OrdinalIgnoreCase))return true;
            }
            return false;
        }
    }

    public string Name { get => Identity.Name; set => Identity.Name = value; }
    public string HeroProperNameOverride { get; set; }
    public string TypeId { get => Identity.TypeId; set => Identity.TypeId = value; }
    public int Team { get => Identity.Team; set => Identity.Team = value; }
    public int PlayerId
    {
        get => Identity.PlayerId;
        set
        {
            if (Identity.PlayerId != value)
            {
                Identity.PlayerId = value;
            }
        }
    }
    public int TeamColorIndex { get => Identity.TeamColorIndex; set => Identity.TeamColorIndex = value; }
    public int TypeTeamColorIndex { get => Identity.TypeTeamColorIndex; set => Identity.TypeTeamColorIndex = value; }
    public bool HasCustomTeamColor { get => Identity.HasCustomTeamColor; set => Identity.HasCustomTeamColor = value; }
    public int UserData { get => Identity.UserData; set => Identity.UserData = value; }
    public Vec2 Pos { get => _transformBound.Entity is { } t ? t.Data.Pos : State.SpawnPosition; set => Transform.SetDirectPosition(value); }
    public float Facing => _transformBound.Entity is { } t ? t.Data.Facing : 0f;
    public bool Alive => State.Alive;
    public UnitFlags Flags { get => State.Flags; set => State.Flags = value; }
    public bool IsCorpse => Death.IsCorpse&&CorpseCarrier==null;
    public bool IsBone => Death.IsBone;
    public bool DeathPresentationGone => Death.PresentationGone;
    public bool Stunned => State.Stunned;
    public bool Disarmed => State.Disarmed;
    public bool Silenced => State.Silenced;
    public bool Snared => State.Snared;
    public bool Ethereal => State.Ethereal;
    public bool Invisible => State.Invisible;
    public bool Detected => State.Detected;
    // 显式A攻击友军/中立时, 临时忽略阵营检查 (攻击指令期间有效)
    public bool ForceAttackIgnoreFaction { get; set; }
    public Classification Classifications { get => Identity.Classifications; set => Identity.Classifications = value; }
    public bool IsHero => Identity.Is(Classification.Hero);
    public bool CanMove => MovementType != MovementType.Disabled && MoveSpeed > 0;
    public bool CanAttack => Attack != null && WeaponSystemRaw.Owner!=null && WeaponSystemRaw.Weapons.Count > 0;
    // Native 651900/6528e0 checks Amov rather than the building/Ancient class.
    // Root suppresses movement without removing it, so rooted Ancients still face attacks.
    public bool NeedsAttackFacing => (this.HasCapability(UnitCapabilities.Movement)||Abilities.Move!=null)
        && Abilities.Move?.IsDisabled!=true;
    // Same Amov gate for casting (executed 0x6F651900/0x6F6528E0: no-Amov -> 0),
    // so units without Amov (e.g. nfgo) skip the cast facing wait entirely.
    public bool NeedsMovementFacing => NeedsAttackFacing;

    // 数值
    public float MaxLife => Stats.MaxLife;
    public float MaxMana => Health.MaxMana;
    public float Armor => Stats.Armor;
    public float MoveSpeed => Stats.MoveSpeed;
    public float AttackDamage => Stats.AttackDamage;
    public float AttackSpeedMul => Stats.AttackSpeedMul;
    public float AttackSpeedFactor => Stats.AttackSpeedFactor;
    public float AttackInterval => Stats.AttackInterval;
    public float AttackRange { get => Stats.AttackRange+Stats.TechAttackRangeBonus;
        set => Stats.AttackRange = value; }
    public float DamagePoint { get => Stats.DamagePoint; set => Stats.DamagePoint = value; }
    public float Backswing { get => Stats.Backswing; set => Stats.Backswing = value; }
    public float CastPointSeconds { get => Stats.CastPointSeconds; set => Stats.CastPointSeconds = value; }
    public float CastBackswingSeconds { get => Stats.CastBackswingSeconds; set => Stats.CastBackswingSeconds = value; }
    public float BaseAttackTime { get => Stats.BaseAttackTime; set => Stats.BaseAttackTime = value; }
    public AttackType AttackType { get => Stats.AttackType; set => Stats.AttackType = value; }
    public DefenseType DefenseType { get => Stats.DefenseType; set => Stats.DefenseType = value; }
    public TargetFlags TargetType { get => Identity.TargetType; set => Identity.TargetType = value; }
    public int XpBounty { get => Stats.XpBounty; set => Stats.XpBounty = value; }
    public int GoldBountyBase { get => Stats.GoldBountyBase; set => Stats.GoldBountyBase = value; }
    public int GoldBountyDice { get => Stats.GoldBountyDice; set => Stats.GoldBountyDice = value; }
    public int GoldBountySides { get => Stats.GoldBountySides; set => Stats.GoldBountySides = value; }
    public int LumberBountyBase { get=>Stats.LumberBountyBase;set=>Stats.LumberBountyBase=value; }
    public int LumberBountyDice { get=>Stats.LumberBountyDice;set=>Stats.LumberBountyDice=value; }
    public int LumberBountySides { get=>Stats.LumberBountySides;set=>Stats.LumberBountySides=value; }
    public int TargetPriority { get => Stats.TargetPriority; set => Stats.TargetPriority = value; }
    public float CollisionSize { get => Stats.CollisionSize; set => Stats.CollisionSize = value; }
    public MovementType MovementType { get => Stats.MovementType; set => Stats.MovementType = value; }
    public float FlyHeight { get => Stats.FlyHeight; set => Stats.FlyHeight = value; }
    public bool IsBuilding { get => Stats.IsBuilding; set => Stats.IsBuilding = value; }
    public int FormationRank { get => Stats.FormationRank; set => Stats.FormationRank = value; }
    public bool RepulseEnabled { get => Stats.RepulseEnabled; set => Stats.RepulseEnabled = value; }
    public float RepulseParameter { get => Stats.RepulseParameter; set => Stats.RepulseParameter = value; }
    public int RepulseGroup { get => Stats.RepulseGroup; set => Stats.RepulseGroup = value; }
    public int RepulsePriority { get => Stats.RepulsePriority; set => Stats.RepulsePriority = value; }

    // UnitData.slk 残留字段接线 (Task 2 缺口补全)
    public int Threat { get => Stats.Threat; set => Stats.Threat = value; }
    public float FatSightRadius { get => Stats.FatSightRadius; set => Stats.FatSightRadius = value; }
    public float MoveFloor { get => Stats.MoveFloor; set => Stats.MoveFloor = value; }
    public float OrientInterp { get => Stats.OrientInterp; set => Stats.OrientInterp = value; }
    public int CargoSize { get => Stats.CargoSize; set => Stats.CargoSize = value; }

    // 生命/法力
    public float Life { get => Health.Life; set => Health.Life = value; }
    public float Mana { get => Health.Mana; set => Health.Mana = value; }
    public float MaxManaBase { get => Health.MaxManaBase; set => Health.MaxManaBase = value; }
    public float LifeRegen { get => Health.LifeRegen; set => Health.LifeRegen = value; }
    public float AlwaysLifeRegenBonus { get => Health.AlwaysLifeRegenBonus;
        set => Health.AlwaysLifeRegenBonus = value; }
    public float ManaRegen { get => Health.ManaRegen; set => Health.ManaRegen = value; }
    public LifeRegenType LifeRegenType { get => Health.LifeRegenType; set => Health.LifeRegenType = value; }
    // 属性开关与计数式 StateMod 都是合法来源；读取必须合并，否则技能加的状态不会进入伤害/目标管线。
    public bool Invulnerable { get => Health.Invulnerable || State.Invulnerable || State.Is(StateModType.Phased); set => Health.Invulnerable = value; }
    public bool MagicImmune { get => Health.MagicImmune || State.MagicImmune; set => Health.MagicImmune = value; }
    public float EvasionChance { get => Health.EvasionChance; set => Health.EvasionChance = value; }
    public float MaxLifeBonus { get => Stats.MaxLifeBonus; set => Stats.MaxLifeBonus = value; }
    public float MaxManaBonus { get => Health.MaxManaBonus; set => Health.MaxManaBonus = value; }
    public float ArmorBonus { get => Stats.ArmorBonus; set => Stats.ArmorBonus = value; }
    public float SpeedBonus { get => Stats.SpeedBonus; set => Stats.SpeedBonus = value; }
    public float DamageBonus { get => Stats.DamageBonus; set => Stats.DamageBonus = value; }
    public float AttackSpeedBonusPct { get => Stats.AttackSpeedBonusPct; set => Stats.AttackSpeedBonusPct = value; }

    // 数值 base (工厂用)
    public float MaxLifeBase { get => Stats.MaxLifeBase; set => Stats.MaxLifeBase = value; }
    public float ArmorBase { get => Stats.ArmorBase; set => Stats.ArmorBase = value; }
    public float MoveSpeedBase { get => Stats.MoveSpeedBase; set => Stats.MoveSpeedBase = value; }
    public float AttackDamageBase { get => Stats.AttackDamageBase; set => Stats.AttackDamageBase = value; }

    // AI/索敌
    public bool AutoAttack
    {
        get => AiOrNull is { } aiBound ? aiBound.AutoAttack : AutoAttackDefault;
        set { AutoAttackDefault = value; if (EcsUnit?.GetComponent<UnitAiState>() is { } aiBound && aiBound.Data.Owner != null) aiBound.Data.AutoAttack = value; }
    }
    public bool CanFlee
    {
        get => AiOrNull is { } aiBound ? aiBound.CanFlee : CanFleeDefault;
        set { CanFleeDefault = value; if (EcsUnit?.GetComponent<UnitAiState>() is { } aiBound && aiBound.Data.Owner != null) aiBound.Data.CanFlee = value; }
    }
    public float AcquisitionRange
    {
        get => AiOrNull is { } aiBound ? aiBound.AcquisitionRange : AcquisitionRangeDefault;
        set { AcquisitionRangeDefault = value; if (EcsUnit?.GetComponent<UnitAiState>() is { } aiBound && aiBound.Data.Owner != null) aiBound.Data.AcquisitionRange = value; }
    }
    public float TurnRate { get => Transform.TurnRate; set => Transform.TurnRate = value; }
    public float FacingWindow { get => Transform.FacingWindow; set => Transform.FacingWindow = value; }
    public int LastMovedTick => Transform.LastMovedTick;

    // 死亡
    public bool Decays { get => Death.Decays; set => Death.Decays = value; }
    public float DeathAnimTime { get => Death.DeathAnimTime; set => Death.DeathAnimTime = value; }
    public float DecayTime { get => Death.DecayTime; set => Death.DecayTime = value; }
    public float BoneDecayTime { get => Death.BoneDecayTime; set => Death.BoneDecayTime = value; }
}
