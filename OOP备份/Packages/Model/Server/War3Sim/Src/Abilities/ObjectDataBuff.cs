using System;

namespace ET.OpenWC3;

// Data-backed buff placeholder for effects whose behavior is driven by JASS.
// It participates in the normal timed buff lifecycle and exposes source/caster/rawcode immediately.
//
// Standard ObjectDataBuff object data controls presentation. Effect magnitudes belong to
// the applying ability's template; DataA has no universal damage meaning.
// Only explicit project extension fields (b*) are interpreted here.


public sealed class ObjectDataBuff : Ability, IMovementSpeedLimits
{
    public ObjectDataBuff() { _intrinsicMorphPersistence = true; }

    ObjectDataBuff(bool positive, bool magic, bool timedLife, bool stealable)
    {
        _intrinsicMorphPersistence = true;
        _positive = positive;
        _magic = magic;
        TimedLife = timedLife;
        _spellStealable = stealable;
        BuffState.DisplayMarker = true;
    }

    internal void ApplyOnRemove()=>BuffLifecycleSystem.ApplyOnRemove(this);
    internal void ApplyOnAdd()=>BuffLifecycleSystem.ApplyOnAdd(this);
    protected bool _positive { get => BuffState.Positive; set => BuffState.Positive = value; }
    public bool Positive => _positive;
    protected bool _magic { get => BuffState.Magic; set => BuffState.Magic = value; }
    public bool Magic => _magic;
    protected bool _physical { get => BuffState.Physical; set => BuffState.Physical = value; }
    public bool Physical => _physical;
    public bool TimedLife { get => BuffState.TimedLife; protected set => BuffState.TimedLife = value; }
    public bool Aura { get => BuffState.Aura; protected set => BuffState.Aura = value; }
    public bool ExpirationRunsWhilePaused { get => BuffState.ExpirationRunsWhilePaused; protected set => BuffState.ExpirationRunsWhilePaused = value; }
    protected bool _spellStealable { get => BuffState.SpellStealable; set => BuffState.SpellStealable = value; }
    public bool SpellStealable => _spellStealable;
    public UnitLegacy Caster { get => BuffState.Caster; set => BuffState.Caster = value; }
    public Ability SourceAbility { get => BuffState.SourceAbility; set => BuffState.SourceAbility = value; }
    internal bool SourceContextCaptured { get => BuffState.SourceContextCaptured; set => BuffState.SourceContextCaptured = value; }
    public int SpellStealLevelIndex { get => BuffState.SpellStealLevelIndex; private set => BuffState.SpellStealLevelIndex = value; }
    public int SpellStealSourcePriority { get => BuffState.SpellStealSourcePriority; private set => BuffState.SpellStealSourcePriority = value; }
    public bool DispelSourceRequiresLevel { get => BuffState.DispelSourceRequiresLevel; private set => BuffState.DispelSourceRequiresLevel = value; }
    public float SpellStealRemainingFraction=>BuffLifecycleSystem.SpellStealRemainingFraction(this);
    internal void CaptureSourceContext(int level,Ability source)=>BuffLifecycleSystem.CaptureSourceContext(this,level,source);
    public void CopyInstalledSourceContext(ObjectDataBuff source)=>BuffLifecycleSystem.CopyInstalledSourceContext(this,source);
    public float Duration { get => BuffState.Duration; set => BuffState.Duration = value; }
    public bool Permanent { get => BuffState.Permanent; set => BuffState.Permanent = value; }
    int ExpireTickFallback { get => BuffState.ExpireTickFallback; set => BuffState.ExpireTickFallback = value; }
    internal void StashExpireTick(int value) => ExpireTickFallback = value;
    internal int ExpireTick
    {
        get => Member.Entity is { } m ? m.ExpireTick : ExpireTickFallback;
        set { if (Member.Entity is { } m) m.ExpireTick = value; else ExpireTickFallback = value; }
    }
    protected void RefreshExpiration(bool roundUp=false)=>BuffLifecycleSystem.RefreshExpiration(this,roundUp);
    public void ApplyDuration(float normalDuration, float heroDuration)=>BuffLifecycleSystem.ApplyDuration(this,normalDuration,heroDuration);
    public void BindBuffObjectData(string rawcode, ET.OpenWC3.Game.War3TypeData data, int level,
        UnitLegacy caster = null, Ability sourceAbility = null)
        =>BuffLifecycleSystem.BindBuffObjectData(this,rawcode,data,level,caster,sourceAbility);
    public float RemainingSeconds=>BuffLifecycleSystem.RemainingSeconds(this);
    public string VisualModelPath=>BuffLifecycleSystem.VisualModelPath(this);
    public string VisualAttachmentPoint=>BuffLifecycleSystem.VisualAttachmentPoint(this);
    public bool VisualAllowedWhileAirborne => BuffState.VisualAllowedWhileAirborne || !Aura;
    protected string _visualModelPath { set => BuffState.VisualModelPath = value; }
    protected string _visualAttachmentPoint { set => BuffState.VisualAttachmentPoint = value; }
    protected bool _visualWhileAirborne { set => BuffState.VisualAllowedWhileAirborne = value; }
    internal float VisualAgeElapsed
    {
        get => BuffState.VisualAgeSeconds;
        set { BuffState.VisualAgeSeconds = value; BuffState.HasVisualAgeSeconds = true; }
    }
    public float VisualAgeSeconds=>BuffLifecycleSystem.VisualAgeSeconds(this);
    public void TickExpiration()=>BuffLifecycleSystem.TickExpiration(this);
    public static ObjectDataBuff SanctuaryBuff(float healing, float delay)
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.BuffState.SanctuaryHealing = healing;
        buff.BuffState.SanctuaryInitialDelay = delay;
        buff.BuffState.SanctuaryBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ShadowSightBuff(int playerId)
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.ShadowSightPlayerId = playerId;
        buff.BuffState.ShadowSightBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff SoulGemPrison(UnitLegacy prisoner)
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.BuffState.SoulGemPrisoner = prisoner;
        buff.BuffState.SoulGemPrisonBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff Display(bool positive = true, bool magic = true,
        bool timedLife = false, bool stealable = false)
        => new(positive, magic, timedLife, stealable);
    public static ObjectDataBuff MilitiaLifetime(ET.OpenWC3.Game.War3ObjectData objects,
        string normal, string militia)
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.BuffState.MilitiaLifetimeObjects = objects;
        buff.BuffState.MilitiaLifetimeNormalForm = normal;
        buff.BuffState.MilitiaLifetimeMilitiaForm = militia;
        buff.BuffState.MilitiaLifetimeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff StunTemplate()
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.StunTemplateMarker = true;
        return buff;
    }

    public static ObjectDataBuff CycloneTemplate()
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.CycloneTemplateMarker = true;
        return buff;
    }

    public static ObjectDataBuff SentryWardBuff()
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.TimedLife = true;
        buff.BuffState.SentryWardBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff SpellShieldRuneBuff()
    {
        ObjectDataBuff buff = new();
        buff.IncomingSpellBlockPriority = 0x2b;
        buff.BuffState.SpellShieldRuneBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff InvisibilityBuff(float transitionTime)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.InvisibilityTransitionTime = transitionTime;
        buff.BuffState.InvisibilityBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff PhaseShiftBuff()
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.BuffState.PhaseShiftBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff EntanglingRootsBuff(float damagePerSecond)
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.EntanglingRootsInitialDamagePerSecond = damagePerSecond;
        buff.BuffState.EntanglingRootsBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff CycloneBuff(bool alternateMode = true)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.ExpirationRunsWhilePaused = true;
        buff._positive = false;
        buff._magic = alternateMode;
        buff.BuffState.CycloneBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff VolcanoHitBuff(float damage)
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.VolcanoHitDamage = damage;
        buff.BuffState.VolcanoHitBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff DrunkenHazeBuff(float missChance, float moveSpeedReduction, float fireDamageIncrease)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.DrunkenHazeMissChance = missChance;
        buff.BuffState.DrunkenHazeMoveSpeedReduction = moveSpeedReduction;
        buff.BuffState.DrunkenHazeFireDamageIncrease = fireDamageIncrease;
        buff.BuffState.DrunkenHazeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff FrostNovaBuff(float moveSpeedReduction, float attackSpeedReduction)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.FrostNovaInitialMoveSpeedReduction = moveSpeedReduction;
        buff.BuffState.FrostNovaInitialAttackSpeedReduction = attackSpeedReduction;
        buff.BuffState.FrostNovaBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff BanishBuff(float moveSpeedReduction, float attackSpeedReduction)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.SpellStealable = false;
        buff.BuffState.BanishInitialMoveSpeedReduction = moveSpeedReduction;
        buff.BuffState.BanishInitialAttackSpeedReduction = attackSpeedReduction;
        buff.BuffState.BanishBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff AcidBombBuff(float moveReduction, float attackReduction,
        float armorReduction, float damage, float interval)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.AcidBombMoveReduction = moveReduction;
        buff.BuffState.AcidBombAttackReduction = attackReduction;
        buff.BuffState.AcidBombArmorReduction = armorReduction;
        buff.BuffState.AcidBombDamage = damage;
        buff.BuffState.AcidBombDamageInterval = interval;
        buff.BuffState.AcidBombBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff BattleRoarBuff(float attackDamageBonus, float armorBonus, float lifeRegeneration)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.BattleRoarAttackDamageBonus = attackDamageBonus;
        buff.BuffState.BattleRoarArmorBonus = armorBonus;
        buff.BuffState.BattleRoarLifeRegeneration = lifeRegeneration;
        buff.BuffState.BattleRoarBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ItemAreaBuff(bool moveSpeed, float amount)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.ItemAreaBuffMoveSpeed = moveSpeed;
        buff.BuffState.ItemAreaBuffAmount = amount;
        buff.BuffState.ItemAreaBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff MetamorphosisBuff(ET.OpenWC3.Game.War3ObjectData objects,
        string normalFormUnitId, float lifeBonus)
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.BuffState.MetamorphosisObjects = objects;
        buff.BuffState.MetamorphosisNormalFormUnitId = normalFormUnitId;
        buff.BuffState.MetamorphosisLifeBonus = lifeBonus;
        buff.BuffState.MetamorphosisBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff TimedLifeBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.TimedLife = true;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.TimedLifeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff TimedLifeBuff(float duration, bool permanent = false)
    {
        ObjectDataBuff buff = TimedLifeBuff();
        buff.Duration = Math.Max(0, duration);
        buff.Permanent = permanent;
        buff.BuffState.TimedLifeDurationConfigured = true;
        return buff;
    }

    public static ObjectDataBuff FrostBreathBuff(float damagePerSecond)
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.FrostBreathDamagePerSecond = damagePerSecond;
        buff.BuffState.FrostBreathBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ChemicalRageBuff(ET.OpenWC3.Game.War3ObjectData objects, string normalFormUnitId)
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.BuffState.ChemicalRageObjects = objects;
        buff.BuffState.ChemicalRageNormalFormUnitId = normalFormUnitId;
        buff.BuffState.ChemicalRageBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ParasiteBuff(ET.OpenWC3.Game.War3ObjectData objects,
        float damagePerSecond, int spawnCount, string spawnUnitRawcode)
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.ParasiteObjects = objects;
        buff.BuffState.ParasiteDamagePerSecond = damagePerSecond;
        buff.BuffState.ParasiteSpawnCount = spawnCount;
        buff.BuffState.ParasiteSpawnUnitRawcode = spawnUnitRawcode;
        buff.BuffState.ParasiteBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff PolymorphBuff(string transformation, int? cargoCost = null,
        ET.OpenWC3.Game.War3TypeData movementForm = default)
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.PolymorphTransformation = transformation;
        buff.BuffState.PolymorphCargoCostActive = cargoCost.HasValue;
        buff.BuffState.PolymorphCargoCost = cargoCost.GetValueOrDefault();
        buff.BuffState.PolymorphMovementForm = movementForm;
        buff.BuffState.PolymorphBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff CarrionBeetleBuff(float duration)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.TimedLife = true;
        buff.BuffState.CarrionBeetleInitialDuration = duration;
        buff.BuffState.CarrionBeetleBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff LightningShieldAoeBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.Positive = false;
        buff.BuffState.LightningShieldAoeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff EatTreeBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.EatTreeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff SoulBurnBuff(float damageAmount, float damagePeriod,
        float damagePenalty, float moveReduction = 0, float attackSpeedReduction = 0)
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.SoulBurnDamageAmount = damageAmount;
        buff.BuffState.SoulBurnDamagePeriod = damagePeriod;
        buff.BuffState.SoulBurnDamagePenalty = damagePenalty;
        buff.BuffState.SoulBurnMoveReduction = moveReduction;
        buff.BuffState.SoulBurnAttackSpeedReduction = attackSpeedReduction;
        buff.BuffState.SoulBurnBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ThunderClapBuff(float moveSpeedReduction, float attackSpeedReduction)
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.ThunderClapMoveSpeedReduction = moveSpeedReduction;
        buff.BuffState.ThunderClapAttackSpeedReduction = attackSpeedReduction;
        buff.BuffState.ThunderClapBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff DoomBuff(ET.OpenWC3.Game.War3ObjectData objects,
        float damagePerSecond, int summonCount, string summonedUnitRawcode,
        float summonedUnitDuration, int? summonPlayer = null, int? summonTeam = null)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.DoomObjects = objects;
        buff.BuffState.DoomDamagePerSecond = damagePerSecond;
        buff.BuffState.DoomSummonCount = summonCount;
        buff.BuffState.DoomSummonedUnitRawcode = summonedUnitRawcode;
        buff.BuffState.DoomSummonedUnitDuration = summonedUnitDuration;
        buff.BuffState.DoomSummonPlayerOverride = summonPlayer;
        buff.BuffState.DoomSummonTeamOverride = summonTeam;
        buff.BuffState.DoomBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff WindWalkBuff(float fadeDuration, float moveSpeedFactor,
        float backstabDamage, string windWalkArt = null, bool cannotMiss = false)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.WindWalkFadeDuration = fadeDuration;
        buff.BuffState.WindWalkMoveSpeedFactor = moveSpeedFactor;
        buff.BuffState.WindWalkBackstabDamage = backstabDamage;
        buff.BuffState.WindWalkBackstabCannotMiss = cannotMiss;
        if (!string.IsNullOrWhiteSpace(windWalkArt)) buff.BuffState.VisualModelPath = windWalkArt;
        buff.BuffState.WindWalkBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff LiquidFireBuff(float damage, float moveSlow, float attackSlow, bool repairAllowed)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Physical = true;
        buff.BuffState.Magic = false;
        buff.BuffState.Positive = false;
        buff.BuffState.LiquidFireInitialMoveSlow = moveSlow;
        buff.BuffState.LiquidFireInitialAttackSlow = attackSlow;
        buff.BuffState.LiquidFireBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff GrabTreeBuff(int maximumAttacks, int enabledAttackIndex,
        float attackSpeedBonus, float damageBonus, float treeDamageBonus)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.GrabTreeMaximumAttacks = maximumAttacks;
        buff.BuffState.GrabTreeEnabledAttackIndex = enabledAttackIndex;
        buff.BuffState.GrabTreeAttackSpeedBonus = attackSpeedBonus;
        buff.BuffState.GrabTreeDamageBonus = damageBonus;
        buff.BuffState.GrabTreeTreeDamageBonus = treeDamageBonus;
        buff.BuffState.GrabTreeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ItemRegenerationBuff(float lifePerSecond, float manaPerSecond,
        bool dispelOnAttack = true)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.ItemRegenerationLifePerSecond = lifePerSecond;
        buff.BuffState.ItemRegenerationManaPerSecond = manaPerSecond;
        buff.BuffState.ItemRegenerationDispelOnAttack = dispelOnAttack;
        buff.BuffState.ItemRegenerationBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff IllusionModifierBuff(float damageDealtFactor, float damageReceivedFactor,
        string buffTipFallback = "Illusion")
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.TimedLife = true;
        buff.BuffState.IllusionDamageDealtFactor = damageDealtFactor;
        buff.BuffState.IllusionDamageReceivedFactor = damageReceivedFactor;
        buff.BuffState.IllusionBuffTipFallback = buffTipFallback;
        buff.BuffState.IllusionModifierBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff SilenceBuff(int attacksPrevented, float missChance = 0,
        float moveSpeedFactor = 0, float attackSpeedFactor = 0)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.SilenceAttacksPrevented = attacksPrevented;
        buff.BuffState.SilenceMissChance = missChance;
        buff.BuffState.SilenceMoveSpeedFactor = moveSpeedFactor;
        buff.BuffState.SilenceAttackSpeedFactor = attackSpeedFactor;
        buff.BuffState.SilenceBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff StunBuff(float duration, string nativeClassId = "BSTN")
    {
        ObjectDataBuff buff = new();
        buff._positive = false;
        buff._magic = false;
        buff._spellStealable = false;
        buff.Duration = duration;
        buff.BuffState.StunBuffMarker = true;
        buff.BuffState.StunNativeClassId = nativeClassId;
        return buff;
    }

    public static ObjectDataBuff FarSightRevealBuff(Vec2 center, float radius, float duration, int detectionMode)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.FarSightRevealCenter = center;
        buff.BuffState.FarSightRevealRadius = radius;
        buff.BuffState.FarSightRevealDetectionMode = detectionMode;
        buff.BuffState.FarSightRevealBuffMarker = true;
        buff.Duration = duration;
        return buff;
    }

    public static ObjectDataBuff SoulPreservationBuff(bool useMagicImmunityCleanup)
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.BuffState.SoulPreservationUseMagicImmunityCleanup = useMagicImmunityCleanup;
        buff.BuffState.SoulPreservationBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff DarkConversionBuff(string resultId)
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff._positive = false;
        buff.BuffState.DarkConversionResultId = resultId;
        buff.BuffState.DarkConversionBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff AvatarBuff(float duration, float hpBonus, float dmgBonus,
        float armorBonus, bool useMagicImmunityCleanup)
    {
        ObjectDataBuff buff = new();
        buff._magic = false;
        buff.Duration = duration;
        buff.Permanent = duration <= 0;
        buff.BuffState.AvatarBuffHp = hpBonus;
        buff.BuffState.AvatarBuffDmg = dmgBonus;
        buff.BuffState.AvatarBuffArmor = armorBonus;
        buff.BuffState.AvatarBuffUseMagicImmunityCleanup = useMagicImmunityCleanup;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.AvatarBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff WhirlWindCasterBuff(ObjectDataAbility ability, float duration)
    {
        ObjectDataBuff buff = new();
        int pulses = Math.Max(1, (int)(duration * 5));
        buff.BuffState.WhirlWindCasterBuffMarker = true;
        buff.BuffState.WhirlWindCasterAbility = ability;
        buff.BuffState.WhirlWindCasterPulsesRemaining = pulses;
        buff.BuffState.WhirlWindCasterPulseDamage = WhirlWindAbilitySystem.DamagePerSecond(ability) * duration / pulses;
        buff.Duration = pulses * WhirlWindAbilitySystem.DamageInterval;
        return buff;
    }

    public static ObjectDataBuff LegacyBloodlustBuff(float attackSpeed, float moveSpeed)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.LegacyBloodlustBuffMarker = true;
        buff.BuffState.LegacyBloodlustAttackSpeed = attackSpeed;
        buff.BuffState.LegacyBloodlustMoveSpeed = moveSpeed;
        return buff;
    }

    public static ObjectDataBuff LegacySilenceBuff()
    {
        ObjectDataBuff buff = SilenceBuff(8);
        buff.BuffState.LegacySilenceBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff DivineShieldBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.DivineShieldBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff FaerieFireBuff(float armorReduction)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.FaerieFireArmorReduction = armorReduction;
        buff.BuffState.FaerieFireBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff HealBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.HealBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff SleepBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.ExpirationRunsWhilePaused = true;
        buff.BuffState.Positive = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.VisualAttachmentPoint = "overhead";
        buff.BuffState.SleepBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff SleepProtectionBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.ExpirationRunsWhilePaused = true;
        buff.BuffState.Positive = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.SleepProtectionBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff RoarBuff(float damageIncreaseFactor, float armorBonus = 0,
        float lifeRegeneration = 0, float manaRegeneration = 0)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.RoarInitialDamageFactor = damageIncreaseFactor;
        buff.BuffState.RoarInitialArmorBonus = armorBonus;
        buff.BuffState.RoarInitialLifeRegeneration = lifeRegeneration;
        buff.BuffState.RoarInitialManaRegeneration = manaRegeneration;
        buff.BuffState.RoarBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff DrainBonusBuff(float lifeDecayPerSecond, float manaDecayPerSecond)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.DrainBonusLifeDecayPerSecond = lifeDecayPerSecond;
        buff.BuffState.DrainBonusManaDecayPerSecond = manaDecayPerSecond;
        buff.BuffState.DrainBonusBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ColdArrowsBuff(float moveSpeedReduction, float attackSpeedReduction)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.ColdArrowsInitialMoveSpeedReduction = moveSpeedReduction;
        buff.BuffState.ColdArrowsInitialAttackSpeedReduction = attackSpeedReduction;
        buff.BuffState.ColdArrowsBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff UnholyFrenzyBuff(float attackSpeedFactor, float damagePerSecond)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.UnholyFrenzyAttackSpeedFactor = attackSpeedFactor;
        buff.BuffState.UnholyFrenzyDamagePerSecond = damagePerSecond;
        buff.BuffState.UnholyFrenzyBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff BreathOfFireBurnBuff(float damagePerSecond)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.BreathOfFireBurnDamagePerSecond = damagePerSecond;
        buff.BuffState.BreathOfFireBurnBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff InnerFireBuff(float damageIncreaseFactor, float armorBonus,
        float lifeRegeneration)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.InnerFireDamageIncreaseFactor = damageIncreaseFactor;
        buff.BuffState.InnerFireArmorBonus = armorBonus;
        buff.BuffState.InnerFireLifeRegeneration = lifeRegeneration;
        buff.BuffState.InnerFireBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff EnsnareBuff(float airUnitHeight, float lowerDuration = 0f,
        bool magical = false, float meleeRange = 0f)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = magical;
        buff.BuffState.Physical = !magical;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.EnsnareAirUnitHeight = airUnitHeight;
        buff.BuffState.EnsnareLowerDuration = lowerDuration;
        buff.BuffState.EnsnareMeleeRange = meleeRange;
        buff.BuffState.EnsnareBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff PermanentImmolationCasterBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.PermanentImmolationCasterBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ImmolationVictimBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.Physical = true;
        buff.BuffState.Magic = false;
        buff.BuffState.ExpirationRunsWhilePaused = true;
        buff.BuffState.ImmolationVictimBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff DeathDecayBuff(float fraction, float initialDelay)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.DeathDecayFraction = fraction;
        buff.BuffState.DeathDecayInitialDelay = initialDelay;
        buff.BuffState.DeathDecayBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ImpaleBuff(float damage, float airTime)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.ExpirationRunsWhilePaused = true;
        buff.BuffState.Positive = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.ImpaleDamage = damage;
        buff.BuffState.ImpaleAirTime = airTime;
        buff.BuffState.ImpaleBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff FrostArmorBuff(float armor, float slowDuration, string slowRawcode,
        ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.FrostArmorArmor = armor;
        buff.BuffState.FrostArmorSlowDuration = slowDuration;
        buff.BuffState.FrostArmorSlowRawcode = slowRawcode;
        buff.BuffState.FrostArmorObjects = objects;
        buff.BuffState.VisualAttachmentPoint = "chest";
        buff.BuffState.FrostArmorBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff VoodooBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.VoodooBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff EarthquakeBuff(ObjectDataAbility sourceAbility, float moveSpeedReduction)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.EarthquakeInitialReduction = moveSpeedReduction;
        buff.BuffState.EarthquakeSourceAbility = sourceAbility;
        buff.BuffState.EarthquakeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff FreezingBreathBuff()
    {
        ObjectDataBuff buff = new();
        buff.PausesConstruction = true;
        buff.BuffState.Positive = false;
        buff.BuffState.FreezingBreathBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff CorrosiveBreathBuff(float damagePerSecond)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.CorrosiveDamagePerSecond = damagePerSecond;
        buff.BuffState.CorrosiveBreathBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff PlagueBuff(float damagePerSecond)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.PlagueDamagePerSecond = damagePerSecond;
        buff.BuffState.PlagueBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff SpiritLinkBuff(ObjectDataAbility sourceAbility, float transferredFraction)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.SpiritLinkInitialTransferredFraction = transferredFraction;
        buff.BuffState.SpiritLinkBuffMarker = true;
        buff.MembershipFamily = typeof(ObjectDataBuff);
        return buff;
    }

    public static ObjectDataBuff SubmergeBuff(string submergedUnit, string submergedArt)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.SubmergeUnitRawcode = submergedUnit;
        buff.BuffState.SubmergeArtRawcode = submergedArt;
        buff.BuffState.SubmergeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff RainOfFireBuff(float damagePerSecond)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.RainOfFireDamagePerSecond = damagePerSecond;
        buff.BuffState.RainOfFireBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ShadowStrikeBuff(float decayingDamage, float damageInterval,
        float moveSpeedReduction, float attackSpeedReduction, float recoveryPower = 1)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.ShadowStrikeDecayingDamage = decayingDamage;
        buff.BuffState.ShadowStrikeDamageInterval = damageInterval;
        buff.BuffState.ShadowStrikeMoveSpeedReduction = moveSpeedReduction;
        buff.BuffState.ShadowStrikeAttackSpeedReduction = attackSpeedReduction;
        buff.BuffState.ShadowStrikeRecoveryPower = recoveryPower;
        buff.BuffState.ShadowStrikeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff MagicLeashBuff(bool immobilizes)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = !immobilizes;
        buff.BuffState.MagicLeashImmobilizes = immobilizes;
        buff.BuffState.MagicLeashBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff PurgeBuff(float moveSpeedFactor, float attackSpeedFactor,
        float slowDuration, float pauseDuration = 0)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.Positive = false;
        buff.BuffState.PurgeInitialMoveSpeedFactor = moveSpeedFactor;
        buff.BuffState.PurgeInitialAttackSpeedFactor = attackSpeedFactor;
        buff.BuffState.PurgeSlowDuration = slowDuration;
        buff.BuffState.PurgePauseDuration = pauseDuration;
        buff.BuffState.PurgeBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff TornadoDamageBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.TornadoDamageBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff PhoenixFireBuff(float damagePerSecond)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.PhoenixFireDamagePerSecond = damagePerSecond;
        buff.BuffState.PhoenixFireBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff AnimatedDeadInvulnerabilityBuff()
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.AnimatedDeadInvulnerabilityBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff BloodlustBuff(float attackSpeedFactor, float moveSpeedFactor, float scaleFactor)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.BloodlustInitialAttackFactor = attackSpeedFactor;
        buff.BuffState.BloodlustInitialMoveFactor = moveSpeedFactor;
        buff.BuffState.BloodlustScaleFactor = scaleFactor;
        buff.BuffState.BloodlustBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff BlackArrowMarkBuff(ET.OpenWC3.Game.War3ObjectData objects,
        UnitLegacy source, string unitId, int count, float summonDuration)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.BlackArrowMarkObjects = objects;
        buff.BuffState.BlackArrowMarkSource = source;
        buff.BuffState.BlackArrowMarkUnitId = unitId;
        buff.BuffState.BlackArrowMarkCount = count;
        buff.BuffState.BlackArrowMarkSummonDuration = summonDuration;
        buff.BuffState.BlackArrowMarkBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff CloudOfFogBuff(ObjectDataAbility source,int attacksPrevented,
        float missChance,float attackSpeedFactor)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.CloudOfFogSourceAbility = source;
        buff.BuffState.CloudOfFogAttacksPrevented = attacksPrevented;
        buff.BuffState.CloudOfFogMissChance = missChance;
        buff.BuffState.CloudOfFogAttackSpeedFactor = attackSpeedFactor;
        buff.BuffState.CloudOfFogBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff ManaFlareBuff(float armor)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.ManaFlareInitialArmor = armor;
        buff.BuffState.ManaFlareBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff FlatAuraBuff(int kind, float amount)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.FlatAuraKind = kind;
        buff.BuffState.FlatAuraAmount = amount;
        buff.BuffState.FlatAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff SlowAuraBuff(float moveSpeedFactor, float attackSpeedFactor)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.Positive = moveSpeedFactor >= 0 && attackSpeedFactor >= 0;
        buff.BuffState.SlowAuraMoveSpeedFactor = moveSpeedFactor;
        buff.BuffState.SlowAuraAttackSpeedFactor = attackSpeedFactor;
        buff.BuffState.SlowAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff ThornsAuraBuff(float returnedDamage, bool percentage)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.ThornsAuraReturnedDamage = returnedDamage;
        buff.BuffState.ThornsAuraPercentage = percentage;
        buff.BuffState.ThornsAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff BrillianceAuraBuff(float manaRegeneration, bool percentBonus)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.BrillianceInitialManaRegeneration = manaRegeneration;
        buff.BuffState.BrilliancePercentBonus = percentBonus;
        buff.BuffState.BrillianceAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff LifeRegenerationAuraBuff(float lifeRegeneration, bool percentOfMaximumLife)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.VisualAllowedWhileAirborne = true;
        buff.BuffState.LifeRegenInitialLifeRegeneration = lifeRegeneration;
        buff.BuffState.LifeRegenPercentOfMaximumLife = percentOfMaximumLife;
        buff.BuffState.LifeRegenAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff ManaRegenerationAuraBuff(float manaRegeneration, bool percentOfMaximumMana)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.VisualAllowedWhileAirborne = true;
        buff.BuffState.ManaRegenInitialManaRegeneration = manaRegeneration;
        buff.BuffState.ManaRegenPercentOfMaximumMana = percentOfMaximumMana;
        buff.BuffState.ManaRegenAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff CommandAuraBuff(float damageFactor, bool affectsMelee, bool affectsRanged, bool flatBonus)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.Positive = damageFactor >= 0;
        buff.BuffState.CommandDamageFactor = damageFactor;
        buff.BuffState.CommandAffectsMelee = affectsMelee;
        buff.BuffState.CommandAffectsRanged = affectsRanged;
        buff.BuffState.CommandFlatBonus = flatBonus;
        buff.BuffState.CommandAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff UnholyAuraBuff(float moveSpeedFactor, float lifeRegeneration, bool percentLifeRegeneration)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.UnholyMoveSpeedFactor = moveSpeedFactor;
        buff.BuffState.UnholyLifeRegeneration = lifeRegeneration;
        buff.BuffState.UnholyPercentLifeRegeneration = percentLifeRegeneration;
        buff.BuffState.UnholyAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff NeutralRegenAuraBuff(float lifeFactor, float manaFactor)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.NeutralRegenLifeFactor = lifeFactor;
        buff.BuffState.NeutralRegenManaFactor = manaFactor;
        buff.BuffState.NeutralRegenAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff DevotionAuraBuff(float armorBonus)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.DevotionArmorBonus = armorBonus;
        buff.BuffState.DevotionAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff EnduranceAuraBuff(float moveSpeedPct, float attackSpeedPct)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.EnduranceMoveSpeedPct = moveSpeedPct;
        buff.BuffState.EnduranceAttackSpeedPct = attackSpeedPct;
        buff.BuffState.EnduranceAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff VampiricAuraBuff(float lifeStealPct)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Aura = true;
        buff.BuffState.VampiricLifeStealPct = lifeStealPct;
        buff.BuffState.VampiricAuraBuffMarker = true;
        buff.VisualAgeElapsed = 0f;
        return buff;
    }

    public static ObjectDataBuff PoisonArrowsBuff(float damagePerSecond, float moveSpeedReduction, float attackSpeedReduction)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.PoisonArrowsInitialDamagePerSecond = damagePerSecond;
        buff.BuffState.PoisonArrowsInitialMoveSpeedReduction = moveSpeedReduction;
        buff.BuffState.PoisonArrowsInitialAttackSpeedReduction = attackSpeedReduction;
        buff.BuffState.PoisonArrowsBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff VenomSpearBuff(float damagePerSecond, float moveSpeedReduction, float attackSpeedReduction, int stackingType)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.Positive = false;
        buff.BuffState.VenomSpearDamagePerSecond = damagePerSecond;
        buff.BuffState.VenomSpearInitialMovement = moveSpeedReduction;
        buff.BuffState.VenomSpearInitialAttack = attackSpeedReduction;
        buff.BuffState.VenomSpearStackingType = stackingType;
        buff.BuffState.VenomSpearBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff IncinerateBuff(ET.OpenWC3.Game.RuntimeIncinerateStats stats, TargetFlags targets, int stacks)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.IncinerateStats = stats;
        buff.BuffState.IncinerateTargets = targets;
        buff.BuffState.IncinerateStacks = stacks;
        buff.BuffState.IncinerateBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff HexBuff(float moveSpeed, string transformationTypeId, ET.OpenWC3.Game.War3TypeData movementForm)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.HexInitialMoveSpeed = moveSpeed;
        buff.BuffState.HexInitialTransformationTypeId = transformationTypeId;
        buff.BuffState.PolymorphMovementForm = movementForm;
        buff.BuffState.HexSourceTargetRules = TargetFlags.Ground | TargetFlags.Air | TargetFlags.Enemy | TargetFlags.Alive | TargetFlags.Vulnerable;
        buff.BuffState.HexBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff CorruptionOrbBuff(float armorReduction)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Positive = false;
        buff.BuffState.CorruptionOrbInitialArmorReduction = armorReduction;
        buff.BuffState.CorruptionOrbBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff BlizzardDotBuff(float initialRate)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.Positive = false;
        buff.BuffState.BlizzardDotInitialRate = initialRate;
        buff.BuffState.BlizzardDotBuffMarker = true;
        return buff;
    }

    public static ObjectDataBuff BlizzardMarkerBuff(float damage)
    {
        ObjectDataBuff buff = new();
        buff.BuffState.Magic = false;
        buff.BuffState.SpellStealable = false;
        buff.BuffState.Positive = true;
        buff.BuffState.BlizzardMarkerDamage = damage;
        buff.BuffState.BlizzardMarkerBuffMarker = true;
        return buff;
    }

    public bool IsDisplayMarker => BuffState.DisplayMarker;
    internal bool IsSpellShieldRuneBuffMarker => BuffState.SpellShieldRuneBuffMarker;
    internal bool IsInvisibilityBuffMarker => BuffState.InvisibilityBuffMarker;
    internal bool IsPhaseShiftBuffMarker => BuffState.PhaseShiftBuffMarker;
    internal bool IsEntanglingRootsBuffMarker => BuffState.EntanglingRootsBuffMarker;
    internal bool IsCycloneBuffMarker => BuffState.CycloneBuffMarker;
    internal bool IsVolcanoHitBuffMarker => BuffState.VolcanoHitBuffMarker;
    internal bool IsDrunkenHazeBuffMarker => BuffState.DrunkenHazeBuffMarker;
    internal bool IsFrostNovaBuffMarker => BuffState.FrostNovaBuffMarker;
    internal bool IsBanishBuffMarker => BuffState.BanishBuffMarker;
    internal bool IsAcidBombBuffMarker => BuffState.AcidBombBuffMarker;
    internal bool IsBattleRoarBuffMarker => BuffState.BattleRoarBuffMarker;
    internal bool IsItemAreaBuffMarker => BuffState.ItemAreaBuffMarker;
    internal bool IsMetamorphosisBuffMarker => BuffState.MetamorphosisBuffMarker;
    internal bool IsTimedLifeBuffMarker => BuffState.TimedLifeBuffMarker;
    internal bool IsFrostBreathBuffMarker => BuffState.FrostBreathBuffMarker;
    internal bool IsChemicalRageBuffMarker => BuffState.ChemicalRageBuffMarker;
    internal bool IsParasiteBuffMarker => BuffState.ParasiteBuffMarker;
    internal bool IsPolymorphBuffMarker => BuffState.PolymorphBuffMarker;
    internal bool IsCarrionBeetleBuffMarker => BuffState.CarrionBeetleBuffMarker;
    internal bool IsLightningShieldAoeBuffMarker => BuffState.LightningShieldAoeBuffMarker;
    internal bool IsEatTreeBuffMarker => BuffState.EatTreeBuffMarker;
    internal bool IsSoulBurnBuffMarker => BuffState.SoulBurnBuffMarker;
    internal bool IsThunderClapBuffMarker => BuffState.ThunderClapBuffMarker;
    internal bool IsDoomBuffMarker => BuffState.DoomBuffMarker;
    internal bool IsWindWalkBuffMarker => BuffState.WindWalkBuffMarker;
    internal bool IsLiquidFireBuffMarker => BuffState.LiquidFireBuffMarker;
    internal bool IsGrabTreeBuffMarker => BuffState.GrabTreeBuffMarker;
    internal bool IsItemRegenerationBuffMarker => BuffState.ItemRegenerationBuffMarker;
    internal bool IsIllusionModifierBuffMarker => BuffState.IllusionModifierBuffMarker;
    internal bool IsSilenceBuffMarker => BuffState.SilenceBuffMarker;
    internal bool IsLegacySilenceBuffMarker => BuffState.LegacySilenceBuffMarker;
    internal bool IsStunBuffMarker => BuffState.StunBuffMarker;
    internal string StunNativeClassId => BuffState.StunNativeClassId ?? "BSTN";
    internal bool IsFarSightRevealBuffMarker => BuffState.FarSightRevealBuffMarker;
    internal Vec2 FarSightRevealCenter => BuffState.FarSightRevealCenter;
    internal float FarSightRevealRadius => BuffState.FarSightRevealRadius;
    internal int FarSightRevealDetectionMode => BuffState.FarSightRevealDetectionMode;
    internal bool IsSoulPreservationBuffMarker => BuffState.SoulPreservationBuffMarker;
    internal bool SoulPreservationUseMagicImmunityCleanup => BuffState.SoulPreservationUseMagicImmunityCleanup;
    internal bool IsDarkConversionBuffMarker => BuffState.DarkConversionBuffMarker;
    internal string DarkConversionResultId => BuffState.DarkConversionResultId ?? "";
    internal bool IsAvatarBuffMarker => BuffState.AvatarBuffMarker;
    internal float AvatarBuffHp => BuffState.AvatarBuffHp;
    internal float AvatarBuffDmg => BuffState.AvatarBuffDmg;
    internal float AvatarBuffArmor => BuffState.AvatarBuffArmor;
    internal bool AvatarBuffUseMagicImmunityCleanup => BuffState.AvatarBuffUseMagicImmunityCleanup;
    internal bool IsWhirlWindCasterBuffMarker => BuffState.WhirlWindCasterBuffMarker;
    internal ObjectDataAbility WhirlWindCasterAbility
    {
        get => BuffState.WhirlWindCasterAbility;
        set => BuffState.WhirlWindCasterAbility = value;
    }
    internal float WhirlWindCasterPulseDamage
    {
        get => BuffState.WhirlWindCasterPulseDamage;
        set => BuffState.WhirlWindCasterPulseDamage = value;
    }
    internal int WhirlWindCasterPulsesRemaining
    {
        get => BuffState.WhirlWindCasterPulsesRemaining;
        set => BuffState.WhirlWindCasterPulsesRemaining = value;
    }
    internal float WhirlWindCasterTickAcc
    {
        get => BuffState.WhirlWindCasterTickAcc;
        set => BuffState.WhirlWindCasterTickAcc = value;
    }
    internal bool WhirlWindCasterCleanupDone
    {
        get => BuffState.WhirlWindCasterCleanupDone;
        set => BuffState.WhirlWindCasterCleanupDone = value;
    }
    internal bool IsLegacyBloodlustBuffMarker => BuffState.LegacyBloodlustBuffMarker;
    internal float LegacyBloodlustAttackSpeed => BuffState.LegacyBloodlustAttackSpeed;
    internal float LegacyBloodlustMoveSpeed => BuffState.LegacyBloodlustMoveSpeed;
    internal bool IsDivineShieldBuffMarker => BuffState.DivineShieldBuffMarker;
    internal bool IsFaerieFireBuffMarker => BuffState.FaerieFireBuffMarker;
    internal bool IsHealBuffMarker => BuffState.HealBuffMarker;
    internal bool IsSleepBuffMarker => BuffState.SleepBuffMarker;
    internal bool IsSleepProtectionBuffMarker => BuffState.SleepProtectionBuffMarker;
    internal bool IsRoarBuffMarker => BuffState.RoarBuffMarker;
    internal bool IsDrainBonusBuffMarker => BuffState.DrainBonusBuffMarker;
    internal bool IsColdArrowsBuffMarker => BuffState.ColdArrowsBuffMarker;
    internal bool IsUnholyFrenzyBuffMarker => BuffState.UnholyFrenzyBuffMarker;
    internal bool IsBreathOfFireBurnBuffMarker => BuffState.BreathOfFireBurnBuffMarker;
    internal bool IsInnerFireBuffMarker => BuffState.InnerFireBuffMarker;
    internal bool IsEnsnareBuffMarker => BuffState.EnsnareBuffMarker;
    internal bool IsPermanentImmolationCasterBuffMarker => BuffState.PermanentImmolationCasterBuffMarker;
    internal bool IsImmolationVictimBuffMarker => BuffState.ImmolationVictimBuffMarker;
    internal bool IsDeathDecayBuffMarker => BuffState.DeathDecayBuffMarker;
    internal bool IsImpaleBuffMarker => BuffState.ImpaleBuffMarker;
    internal bool IsFrostArmorBuffMarker => BuffState.FrostArmorBuffMarker;
    internal bool IsVoodooBuffMarker => BuffState.VoodooBuffMarker;
    internal bool IsEarthquakeBuffMarker => BuffState.EarthquakeBuffMarker;
    internal bool IsFreezingBreathBuffMarker => BuffState.FreezingBreathBuffMarker;
    internal bool IsCorrosiveBreathBuffMarker => BuffState.CorrosiveBreathBuffMarker;
    internal bool IsPlagueBuffMarker => BuffState.PlagueBuffMarker;
    internal bool IsSpiritLinkBuffMarker => BuffState.SpiritLinkBuffMarker;
    internal bool IsSubmergeBuffMarker => BuffState.SubmergeBuffMarker;
    internal bool IsRainOfFireBuffMarker => BuffState.RainOfFireBuffMarker;
    internal bool IsShadowStrikeBuffMarker => BuffState.ShadowStrikeBuffMarker;
    internal bool IsMagicLeashBuffMarker => BuffState.MagicLeashBuffMarker;
    internal bool IsPurgeBuffMarker => BuffState.PurgeBuffMarker;
    internal bool IsTornadoDamageBuffMarker => BuffState.TornadoDamageBuffMarker;
    internal bool IsPhoenixFireBuffMarker => BuffState.PhoenixFireBuffMarker;
    internal bool IsAnimatedDeadInvulnerabilityBuffMarker => BuffState.AnimatedDeadInvulnerabilityBuffMarker;
    internal bool IsBloodlustBuffMarker => BuffState.BloodlustBuffMarker;
    internal bool IsBlackArrowMarkBuffMarker => BuffState.BlackArrowMarkBuffMarker;
    internal bool IsCloudOfFogBuffMarker => BuffState.CloudOfFogBuffMarker;
    internal bool IsManaFlareBuffMarker => BuffState.ManaFlareBuffMarker;
    internal bool IsFlatAuraBuffMarker => BuffState.FlatAuraBuffMarker;
    internal bool IsSlowAuraBuffMarker => BuffState.SlowAuraBuffMarker;
    internal bool IsThornsAuraBuffMarker => BuffState.ThornsAuraBuffMarker;
    internal bool IsBrillianceAuraBuffMarker => BuffState.BrillianceAuraBuffMarker;
    internal bool IsLifeRegenAuraBuffMarker => BuffState.LifeRegenAuraBuffMarker;
    internal bool IsManaRegenAuraBuffMarker => BuffState.ManaRegenAuraBuffMarker;
    internal bool IsCommandAuraBuffMarker => BuffState.CommandAuraBuffMarker;
    internal bool IsUnholyAuraBuffMarker => BuffState.UnholyAuraBuffMarker;
    internal bool IsNeutralRegenAuraBuffMarker => BuffState.NeutralRegenAuraBuffMarker;
    internal bool IsDevotionAuraBuffMarker => BuffState.DevotionAuraBuffMarker;
    internal bool IsEnduranceAuraBuffMarker => BuffState.EnduranceAuraBuffMarker;
    internal bool IsVampiricAuraBuffMarker => BuffState.VampiricAuraBuffMarker;
    internal bool IsPoisonArrowsBuffMarker => BuffState.PoisonArrowsBuffMarker;
    internal bool IsVenomSpearBuffMarker => BuffState.VenomSpearBuffMarker;
    internal bool IsIncinerateBuffMarker => BuffState.IncinerateBuffMarker;
    internal bool IsHexBuffMarker => BuffState.HexBuffMarker;
    internal bool IsCorruptionOrbBuffMarker => BuffState.CorruptionOrbBuffMarker;
    internal bool IsBlizzardDotBuffMarker => BuffState.BlizzardDotBuffMarker;
    internal bool IsBlizzardMarkerBuffMarker => BuffState.BlizzardMarkerBuffMarker;
    internal bool IsBlizzardTimedBuffMarker => BuffState.BlizzardDotBuffMarker || BuffState.BlizzardMarkerBuffMarker;
    public float InvisibilityTransitionTime => BuffState.InvisibilityTransitionTime;
    public float EntanglingRootsInitialDamagePerSecond => BuffState.EntanglingRootsInitialDamagePerSecond;
    public float VolcanoHitDamage { get => BuffState.VolcanoHitDamage; set => BuffState.VolcanoHitDamage = value; }
    public float DrunkenHazeMoveSpeedReduction => BuffState.DrunkenHazeMoveSpeedReduction;
    public float DrunkenHazeMissChance => BuffState.DrunkenHazeMissChance;
    public float DrunkenHazeFireDamageIncrease => BuffState.DrunkenHazeFireDamageIncrease;
    public float FrostNovaInitialMoveSpeedReduction => BuffState.FrostNovaInitialMoveSpeedReduction;
    public float FrostNovaInitialAttackSpeedReduction => BuffState.FrostNovaInitialAttackSpeedReduction;
    public float BanishInitialMoveSpeedReduction => BuffState.BanishInitialMoveSpeedReduction;
    public float BanishInitialAttackSpeedReduction => BuffState.BanishInitialAttackSpeedReduction;
    public float AcidBombMoveReduction => BuffState.AcidBombMoveReduction;
    public float AcidBombAttackReduction => BuffState.AcidBombAttackReduction;
    public float AcidBombArmorReduction => BuffState.AcidBombArmorReduction;
    public float AcidBombDamage { get => BuffState.AcidBombDamage; set => BuffState.AcidBombDamage = value; }
    public float AcidBombDamageInterval { get => BuffState.AcidBombDamageInterval; set => BuffState.AcidBombDamageInterval = value; }
    public float BattleRoarAttackDamageBonus => BuffState.BattleRoarAttackDamageBonus;
    public float BattleRoarArmorBonus => BuffState.BattleRoarArmorBonus;
    public float BattleRoarLifeRegeneration => BuffState.BattleRoarLifeRegeneration;
    public bool ItemAreaBuffMoveSpeed => BuffState.ItemAreaBuffMoveSpeed;
    public float ItemAreaBuffAmount => BuffState.ItemAreaBuffAmount;
    public ET.OpenWC3.Game.War3ObjectData MetamorphosisObjects => BuffState.MetamorphosisObjects;
    public string MetamorphosisNormalFormUnitId => BuffState.MetamorphosisNormalFormUnitId;
    public float MetamorphosisLifeBonus => BuffState.MetamorphosisLifeBonus;
    public string MetamorphosisAlternateFormUnitId
    {
        get => BuffState.MetamorphosisAlternateFormUnitId;
        set => BuffState.MetamorphosisAlternateFormUnitId = value;
    }
    public bool TimedLifeDurationConfigured => BuffState.TimedLifeDurationConfigured;
    public float FrostBreathDamagePerSecond => BuffState.FrostBreathDamagePerSecond;
    public ET.OpenWC3.Game.War3ObjectData ChemicalRageObjects => BuffState.ChemicalRageObjects;
    public string ChemicalRageNormalFormUnitId => BuffState.ChemicalRageNormalFormUnitId;
    public ET.OpenWC3.Game.War3ObjectData ParasiteObjects => BuffState.ParasiteObjects;
    public float ParasiteDamagePerSecond => BuffState.ParasiteDamagePerSecond;
    public int ParasiteSpawnCount => BuffState.ParasiteSpawnCount;
    public string ParasiteSpawnUnitRawcode => BuffState.ParasiteSpawnUnitRawcode;
    public string PolymorphTransformation => BuffState.PolymorphTransformation;
    public bool PolymorphCargoCostActive => BuffState.PolymorphCargoCostActive;
    public int PolymorphCargoCost => BuffState.PolymorphCargoCost;
    public float CarrionBeetleInitialDuration => BuffState.CarrionBeetleInitialDuration;
    public float SoulBurnDamageAmount => BuffState.SoulBurnDamageAmount;
    public float SoulBurnDamagePeriod => BuffState.SoulBurnDamagePeriod;
    public float SoulBurnDamagePenalty => BuffState.SoulBurnDamagePenalty;
    public float SoulBurnMoveReduction => BuffState.SoulBurnMoveReduction;
    public float SoulBurnAttackSpeedReduction => BuffState.SoulBurnAttackSpeedReduction;
    public float ThunderClapMoveSpeedReduction => BuffState.ThunderClapMoveSpeedReduction;
    public float ThunderClapAttackSpeedReduction => BuffState.ThunderClapAttackSpeedReduction;
    internal ET.OpenWC3.Game.War3ObjectData DoomObjects => BuffState.DoomObjects;
    internal float DoomDamagePerSecond => BuffState.DoomDamagePerSecond;
    internal int DoomSummonCount => BuffState.DoomSummonCount;
    internal string DoomSummonedUnitRawcode => BuffState.DoomSummonedUnitRawcode;
    internal float DoomSummonedUnitDuration => BuffState.DoomSummonedUnitDuration;
    internal int? DoomSummonPlayerOverride => BuffState.DoomSummonPlayerOverride;
    internal int? DoomSummonTeamOverride => BuffState.DoomSummonTeamOverride;
    internal float WindWalkFadeDuration => BuffState.WindWalkFadeDuration;
    internal float WindWalkMoveSpeedFactor => BuffState.WindWalkMoveSpeedFactor;
    internal float WindWalkBackstabDamage => BuffState.WindWalkBackstabDamage;
    internal bool WindWalkBackstabCannotMiss => BuffState.WindWalkBackstabCannotMiss;
    internal float LiquidFireInitialMoveSlow => BuffState.LiquidFireInitialMoveSlow;
    internal float LiquidFireInitialAttackSlow => BuffState.LiquidFireInitialAttackSlow;
    internal int GrabTreeMaximumAttacks => BuffState.GrabTreeMaximumAttacks;
    internal int GrabTreeEnabledAttackIndex => BuffState.GrabTreeEnabledAttackIndex;
    internal float GrabTreeAttackSpeedBonus => BuffState.GrabTreeAttackSpeedBonus;
    internal float GrabTreeDamageBonus => BuffState.GrabTreeDamageBonus;
    internal float GrabTreeTreeDamageBonus => BuffState.GrabTreeTreeDamageBonus;
    internal float ItemRegenerationLifePerSecond => BuffState.ItemRegenerationLifePerSecond;
    internal float ItemRegenerationManaPerSecond => BuffState.ItemRegenerationManaPerSecond;
    internal bool ItemRegenerationDispelOnAttack => BuffState.ItemRegenerationDispelOnAttack;
    internal float IllusionDamageDealtFactor => BuffState.IllusionDamageDealtFactor;
    internal float IllusionDamageReceivedFactor => BuffState.IllusionDamageReceivedFactor;
    internal string IllusionBuffTipFallback => BuffState.IllusionBuffTipFallback;
    internal float IllusionArtLifeSpan => ObjectDataArtLifeSpan;
    internal float FaerieFireArmorReduction => BuffState.FaerieFireArmorReduction;
    internal float RoarInitialDamageFactor => BuffState.RoarInitialDamageFactor;
    internal float RoarInitialArmorBonus => BuffState.RoarInitialArmorBonus;
    internal float RoarInitialLifeRegeneration => BuffState.RoarInitialLifeRegeneration;
    internal float RoarInitialManaRegeneration => BuffState.RoarInitialManaRegeneration;
    internal float DrainBonusLifeDecayPerSecond => BuffState.DrainBonusLifeDecayPerSecond;
    internal float DrainBonusManaDecayPerSecond => BuffState.DrainBonusManaDecayPerSecond;
    internal float ColdArrowsInitialMoveSpeedReduction => BuffState.ColdArrowsInitialMoveSpeedReduction;
    internal float ColdArrowsInitialAttackSpeedReduction => BuffState.ColdArrowsInitialAttackSpeedReduction;
    internal float UnholyFrenzyAttackSpeedFactor => BuffState.UnholyFrenzyAttackSpeedFactor;
    internal float UnholyFrenzyDamagePerSecond => BuffState.UnholyFrenzyDamagePerSecond;
    internal float BreathOfFireBurnDamagePerSecond
    {
        get => BuffState.BreathOfFireBurnDamagePerSecond;
        set => BuffState.BreathOfFireBurnDamagePerSecond = value;
    }
    internal double BreathOfFireBurnNextDamageAt
    {
        get => BuffState.BreathOfFireBurnNextDamageAt;
        set => BuffState.BreathOfFireBurnNextDamageAt = value;
    }
    internal double BreathOfFireBurnEndsAt
    {
        get => BuffState.BreathOfFireBurnEndsAt;
        set => BuffState.BreathOfFireBurnEndsAt = value;
    }
    internal float InnerFireDamageIncreaseFactor => BuffState.InnerFireDamageIncreaseFactor;
    internal float InnerFireArmorBonus => BuffState.InnerFireArmorBonus;
    internal float InnerFireLifeRegeneration => BuffState.InnerFireLifeRegeneration;
    internal float EnsnareAirUnitHeight => BuffState.EnsnareAirUnitHeight;
    internal float EnsnareLowerDuration => BuffState.EnsnareLowerDuration;
    internal float EnsnareMeleeRange => BuffState.EnsnareMeleeRange;
    internal float ImmolationVictimStoredDamage
    {
        get => BuffState.ImmolationVictimStoredDamage;
        set => BuffState.ImmolationVictimStoredDamage = value;
    }
    internal float DeathDecayFraction => BuffState.DeathDecayFraction;
    internal float DeathDecayInitialDelay => BuffState.DeathDecayInitialDelay;
    internal float ImpaleInitialAirTime => Math.Max(0, BuffState.ImpaleAirTime);
    internal float ImpaleImpactDamage => BuffState.ImpaleDamage;
    internal float FrostArmorArmor
    {
        get => BuffState.FrostArmorArmor;
        set => BuffState.FrostArmorArmor = value;
    }
    internal float FrostArmorSlowDuration
    {
        get => BuffState.FrostArmorSlowDuration;
        set => BuffState.FrostArmorSlowDuration = value;
    }
    internal string FrostArmorSlowRawcode
    {
        get => BuffState.FrostArmorSlowRawcode;
        set => BuffState.FrostArmorSlowRawcode = value;
    }
    public float SlowDuration => BuffState.FrostArmorSlowDuration;
    public string SlowRawcode => BuffState.FrostArmorSlowRawcode;
    public ET.OpenWC3.Game.War3ObjectData FrostArmorObjects => BuffState.FrostArmorObjects;
    internal float EarthquakeInitialReduction => BuffState.EarthquakeInitialReduction;
    internal ObjectDataAbility EarthquakeSourceAbility => BuffState.EarthquakeSourceAbility;
    internal float CorrosiveDamagePerSecond => BuffState.CorrosiveDamagePerSecond;
    internal float PlagueDamagePerSecond => BuffState.PlagueDamagePerSecond;
    internal float InitialTransferredFraction => BuffState.SpiritLinkInitialTransferredFraction;
    public float TransferredFraction => ET.OpenWC3.Game.SpiritLinkBuffSystem.TransferredFraction(this);
    public string SubmergedUnitRawcode => BuffState.SubmergeUnitRawcode;
    public string SubmergedArtRawcode => BuffState.SubmergeArtRawcode;
    internal float RainOfFireDamagePerSecond => BuffState.RainOfFireDamagePerSecond;
    internal float ShadowStrikeDecayingDamage => BuffState.ShadowStrikeDecayingDamage;
    internal float ShadowStrikeDamageInterval => BuffState.ShadowStrikeDamageInterval;
    internal float ShadowStrikeMoveSpeedReduction => BuffState.ShadowStrikeMoveSpeedReduction;
    internal float ShadowStrikeAttackSpeedReduction => BuffState.ShadowStrikeAttackSpeedReduction;
    internal float ShadowStrikeRecoveryPower => BuffState.ShadowStrikeRecoveryPower;
    public bool Immobilizes => BuffState.MagicLeashImmobilizes;
    internal float PurgeInitialMoveSpeedFactor => BuffState.PurgeInitialMoveSpeedFactor;
    internal float PurgeInitialAttackSpeedFactor => BuffState.PurgeInitialAttackSpeedFactor;
    internal float PurgeSlowDuration => BuffState.PurgeSlowDuration;
    internal float PurgePauseDuration => BuffState.PurgePauseDuration;
    internal float PhoenixFireDamagePerSecond => BuffState.PhoenixFireDamagePerSecond;
    internal float BloodlustInitialAttackFactor => BuffState.BloodlustInitialAttackFactor;
    internal float BloodlustInitialMoveFactor => BuffState.BloodlustInitialMoveFactor;
    internal float BloodlustScaleFactor => BuffState.BloodlustScaleFactor;
    internal ET.OpenWC3.Game.War3ObjectData BlackArrowMarkObjects => BuffState.BlackArrowMarkObjects;
    internal UnitLegacy BlackArrowMarkSource => BuffState.BlackArrowMarkSource;
    internal string BlackArrowMarkUnitId => BuffState.BlackArrowMarkUnitId;
    internal int BlackArrowMarkCount => BuffState.BlackArrowMarkCount;
    internal float BlackArrowMarkSummonDuration => BuffState.BlackArrowMarkSummonDuration;
    internal ObjectDataAbility CloudOfFogSourceAbility => BuffState.CloudOfFogSourceAbility;
    internal int CloudOfFogAttacksPrevented => BuffState.CloudOfFogAttacksPrevented;
    internal float CloudOfFogMissChance => BuffState.CloudOfFogMissChance;
    internal float CloudOfFogAttackSpeedFactor => BuffState.CloudOfFogAttackSpeedFactor;
    internal float ManaFlareInitialArmor => BuffState.ManaFlareInitialArmor;
    internal int FlatAuraKind => BuffState.FlatAuraKind;
    internal float FlatAuraAmount => BuffState.FlatAuraAmount;
    internal UnitLegacy FlatAuraSource
    {
        get => BuffState.FlatAuraSource;
        set => BuffState.FlatAuraSource = value;
    }
    internal ObjectDataAbility FlatAuraSourceAbility
    {
        get => BuffState.FlatAuraSourceAbility;
        set => BuffState.FlatAuraSourceAbility = value;
    }
    internal int FlatAuraLevel
    {
        get => BuffState.FlatAuraLevel;
        set => BuffState.FlatAuraLevel = value;
    }
    internal float FlatAuraOutOfRangeTimer
    {
        get => BuffState.FlatAuraOutOfRangeTimer;
        set => BuffState.FlatAuraOutOfRangeTimer = value;
    }
    internal float SlowAuraMoveSpeedFactor => BuffState.SlowAuraMoveSpeedFactor;
    internal float SlowAuraAttackSpeedFactor => BuffState.SlowAuraAttackSpeedFactor;
    internal float ThornsAuraReturnedDamage => BuffState.ThornsAuraReturnedDamage;
    internal bool ThornsAuraPercentage => BuffState.ThornsAuraPercentage;
    internal ObjectDataAbility ObjectDataAuraSourceAbility
    {
        get => BuffState.ObjectDataAuraSourceAbility;
        set => BuffState.ObjectDataAuraSourceAbility = value;
    }
    internal UnitLegacy ObjectDataAuraSource
    {
        get => BuffState.ObjectDataAuraSource;
        set => BuffState.ObjectDataAuraSource = value;
    }
    internal int ObjectDataAuraLevel
    {
        get => BuffState.ObjectDataAuraLevel;
        set => BuffState.ObjectDataAuraLevel = value;
    }
    internal float ObjectDataAuraOutOfRangeTimer
    {
        get => BuffState.ObjectDataAuraOutOfRangeTimer;
        set => BuffState.ObjectDataAuraOutOfRangeTimer = value;
    }
    internal float BrillianceInitialManaRegeneration => BuffState.BrillianceInitialManaRegeneration;
    internal bool BrilliancePercentBonus => BuffState.BrilliancePercentBonus;
    internal float LifeRegenInitialLifeRegeneration => BuffState.LifeRegenInitialLifeRegeneration;
    internal bool LifeRegenPercentOfMaximumLife => BuffState.LifeRegenPercentOfMaximumLife;
    internal float ManaRegenInitialManaRegeneration => BuffState.ManaRegenInitialManaRegeneration;
    internal bool ManaRegenPercentOfMaximumMana => BuffState.ManaRegenPercentOfMaximumMana;
    internal float CommandDamageFactor => BuffState.CommandDamageFactor;
    internal bool CommandAffectsMelee => BuffState.CommandAffectsMelee;
    internal bool CommandAffectsRanged => BuffState.CommandAffectsRanged;
    internal bool CommandFlatBonus => BuffState.CommandFlatBonus;
    internal float UnholyMoveSpeedFactor => BuffState.UnholyMoveSpeedFactor;
    internal float UnholyLifeRegeneration => BuffState.UnholyLifeRegeneration;
    internal bool UnholyPercentLifeRegeneration => BuffState.UnholyPercentLifeRegeneration;
    internal float NeutralRegenLifeFactor => BuffState.NeutralRegenLifeFactor;
    internal float NeutralRegenManaFactor => BuffState.NeutralRegenManaFactor;
    internal float DevotionArmorBonus
    {
        get => BuffState.DevotionArmorBonus;
        set => BuffState.DevotionArmorBonus = value;
    }
    internal float EnduranceMoveSpeedPct
    {
        get => BuffState.EnduranceMoveSpeedPct;
        set => BuffState.EnduranceMoveSpeedPct = value;
    }
    internal float EnduranceAttackSpeedPct
    {
        get => BuffState.EnduranceAttackSpeedPct;
        set => BuffState.EnduranceAttackSpeedPct = value;
    }
    internal float VampiricLifeStealPct
    {
        get => BuffState.VampiricLifeStealPct;
        set => BuffState.VampiricLifeStealPct = value;
    }
    internal float PoisonArrowsInitialDamagePerSecond => BuffState.PoisonArrowsInitialDamagePerSecond;
    internal float PoisonArrowsInitialMoveSpeedReduction => BuffState.PoisonArrowsInitialMoveSpeedReduction;
    internal float PoisonArrowsInitialAttackSpeedReduction => BuffState.PoisonArrowsInitialAttackSpeedReduction;
    internal float VenomSpearDamagePerSecond => BuffState.VenomSpearDamagePerSecond;
    internal float VenomSpearInitialMovement => BuffState.VenomSpearInitialMovement;
    internal float VenomSpearInitialAttack => BuffState.VenomSpearInitialAttack;
    internal int VenomSpearStackingType => BuffState.VenomSpearStackingType;
    internal ET.OpenWC3.Game.RuntimeIncinerateStats IncinerateStatsValue => BuffState.IncinerateStats;
    internal TargetFlags IncinerateTargetsValue => BuffState.IncinerateTargets;
    internal int IncinerateStacksValue => BuffState.IncinerateStacks;
    internal float HexInitialMoveSpeed => BuffState.HexInitialMoveSpeed;
    internal string HexInitialTransformationTypeId => BuffState.HexInitialTransformationTypeId ?? "";
    internal TargetFlags HexSourceTargetRules
    {
        get => BuffState.HexSourceTargetRules;
        set => BuffState.HexSourceTargetRules = value;
    }
    internal ET.OpenWC3.Game.War3TypeData HexMovementForm => BuffState.PolymorphMovementForm;
    internal float CorruptionOrbInitialArmorReduction => BuffState.CorruptionOrbInitialArmorReduction;
    internal float BlizzardDotInitialRate => BuffState.BlizzardDotInitialRate;
    internal float BlizzardMarkerDamage
    {
        get => BuffState.BlizzardMarkerDamage;
        set => BuffState.BlizzardMarkerDamage = value;
    }
    internal float BlizzardDeadline
    {
        get => BuffState.BlizzardDeadline;
        set => BuffState.BlizzardDeadline = value;
    }
    internal int SilenceAttacksPrevented => BuffState.SilenceAttacksPrevented;
    internal float SilenceMissChance => BuffState.SilenceMissChance;
    internal float SilenceMoveSpeedFactor => BuffState.SilenceMoveSpeedFactor;
    internal float SilenceAttackSpeedFactor => BuffState.SilenceAttackSpeedFactor;
    public float MinimumMovementSpeed => BuffState.PolymorphMovementForm.GetFloat("minSpd",0);
    public float MaximumMovementSpeed => BuffState.PolymorphMovementForm.GetFloat("maxSpd",0);
    internal bool IsStunTemplateMarker => BuffState.StunTemplateMarker;
    internal bool IsCycloneTemplateMarker => BuffState.CycloneTemplateMarker;
    internal bool IsSentryWardBuffMarker => BuffState.SentryWardBuffMarker;
    internal bool IsMilitiaLifetimeBuffMarker => BuffState.MilitiaLifetimeBuffMarker;
    internal ET.OpenWC3.Game.War3ObjectData MilitiaLifetimeObjects => BuffState.MilitiaLifetimeObjects;
    internal string MilitiaLifetimeNormalForm => BuffState.MilitiaLifetimeNormalForm ?? "";
    internal string MilitiaLifetimeMilitiaForm => BuffState.MilitiaLifetimeMilitiaForm ?? "";
    internal bool IsSanctuaryBuffMarker => BuffState.SanctuaryBuffMarker;
    internal float SanctuaryHealing => BuffState.SanctuaryHealing;
    internal float SanctuaryInitialDelay => BuffState.SanctuaryInitialDelay;
    internal bool IsShadowSightBuffMarker => BuffState.ShadowSightBuffMarker;
    internal int ShadowSightPlayerId => BuffState.ShadowSightPlayerId;
    internal bool IsSoulGemPrisonBuffMarker => BuffState.SoulGemPrisonBuffMarker;
    internal UnitLegacy SoulGemPrisoner => BuffState.SoulGemPrisoner;
    internal bool SoulGemWasHidden { get => BuffState.SoulGemWasHidden; set => BuffState.SoulGemWasHidden = value; }
    internal bool SoulGemWasPaused { get => BuffState.SoulGemWasPaused; set => BuffState.SoulGemWasPaused = value; }

    // 数据驱动 Buff 的显示名: 优先取物编 Name, 回退到 rawcode(或通用标签)。
    internal void InvokeBuffAdd()=>ObjectDataBuffLifecycleSystem.OnBuffAdd(this);
    internal void InvokeBuffRemove()=>ObjectDataBuffLifecycleSystem.OnBuffRemove(this);


    /// <summary>
    /// 按顺序读第一个**真正存在于物编**的列。
    /// getter 用 null 区分缺列；显式空白与数值 0 都会终止别名查找。
    /// </summary>
    internal float ReadAny(params string[] fields)
    {
        var d = ObjectData;
        if (d == null) return 0f;
        foreach (string field in fields)
        {
            string raw = d.GetString(field, Math.Max(1, Level), 0, null);
            if (RuntimeObjectNumbers.TryReadFloat(raw, out float parsed)) return parsed;
        }
        return 0f;
    }

    internal void ApplyLife(float bonus)
    {
        if (bonus == 0) return;
        float oldMax = Owner.MaxLife;
        Owner.Stats.MaxLifeBonus += bonus;
        float newMax = Owner.MaxLife;
        if (oldMax > 0) Owner.Life = Math.Min(Owner.MaxLife, Owner.Life * newMax / oldMax);
    }

    internal void ApplyMana(float flat, float mul)
    {
        if (flat != 0)
        {
            float oldMax = Owner.MaxMana;
            Owner.Health.MaxManaBonus += flat;
            float newMax = Owner.MaxMana;
            if (oldMax > 0) Owner.Mana = Math.Min(Owner.MaxMana, Owner.Mana * newMax / oldMax);
        }
        if (mul != 0) Owner.Health.TechMaxManaMul += mul;
    }
}
