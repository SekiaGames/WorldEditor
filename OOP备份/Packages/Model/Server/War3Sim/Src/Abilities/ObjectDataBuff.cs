﻿﻿using System;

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

    internal ObjectDataBuff(bool positive, bool magic, bool timedLife, bool stealable)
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
    internal bool _positive { get => BuffState.Positive; set => BuffState.Positive = value; }
    public bool Positive => _positive;
    internal bool _magic { get => BuffState.Magic; set => BuffState.Magic = value; }
    public bool Magic => _magic;
    protected bool _physical { get => BuffState.Physical; set => BuffState.Physical = value; }
    public bool Physical => _physical;
    public bool TimedLife { get => BuffState.TimedLife; internal set => BuffState.TimedLife = value; }
    public bool Aura { get => BuffState.Aura; protected set => BuffState.Aura = value; }
    public bool ExpirationRunsWhilePaused { get => BuffState.ExpirationRunsWhilePaused; protected set => BuffState.ExpirationRunsWhilePaused = value; }
    internal bool _spellStealable { get => BuffState.SpellStealable; set => BuffState.SpellStealable = value; }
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
