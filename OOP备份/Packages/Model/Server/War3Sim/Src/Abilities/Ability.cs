using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3;

using static AbilityDataSystem;


[EnableClass]
public abstract class Ability
{
    public UnitLegacy Owner { get => _unattached.Owner; set => _unattached.Owner = value; }
    public string Name => AbilityNameTable.Resolve(this);
    public string Rawcode
    {
        get=>_unattached.Rawcode??"";
        set {string old=_unattached.Rawcode??"";if(old==value)return;_unattached.Rawcode=value;Owner?.World?.OnAbilityMembershipKeyChanged(this,old);}
    }
    // Opt-in membership family; ordinary abilities do not populate this index.
    public Type MembershipFamily { get => _unattached.MembershipFamily; protected set => _unattached.MembershipFamily = value; }
    // Game.dll UnitMakeAbilityPermanent changes CAbility +38 on this instance.
    // Negative values are valid; Morph preserves only a positive count.
    public int PermanentReferenceCount
    {
        get => Member.Entity is { } p ? p.PermanentReferenceCount : _unattached.PermanentReferenceCount;
        internal set { if (Member.Entity is { } p) p.PermanentReferenceCount = value; else _unattached.PermanentReferenceCount = value; }
    }
    // CAbility +f0 is independent of explicit permanent references and item flags.
    public bool IntrinsicMorphPersistence => AbilityDispatchSystem.IntrinsicMorphPersistence(this);
    // CAbility +198: Hex/Polymorph effects, independent of visual form changes.
    public bool IsPolymorphEffect => AbilityDispatchSystem.IsPolymorphEffect(this);
    // Spell Book 动态创建的子技能记录其容器。子技能仍参与模拟/JASS，
    // 但命令卡只显示容器本身，避免把隐藏被动和内部技能摊到主面板。
    internal EntityRef<AbilityAspect> Member { get => _unattached.Member; set => _unattached.Member = value; }
    internal AbilityUnattachedState _unattached = new();
    internal ref AbilityCastState CastState => ref (Member.Entity is { } castMember ? ref castMember.Cast : ref _unattached.Cast);
    internal ref AbilityBuffState BuffState => ref (Member.Entity is { } buffMember ? ref buffMember.Buff : ref _unattached.Buff);
    internal ref AbilityAttackState AttackState => ref (Member.Entity is { } attackMember ? ref attackMember.Attack : ref _unattached.Attack);
    internal ref AbilityMoveState MoveState => ref (Member.Entity is { } moveMember ? ref moveMember.Move : ref _unattached.Move);
    internal ref AbilityWarpState WarpState => ref (Member.Entity is { } warpMember ? ref warpMember.Warp : ref _unattached.Warp);
    internal ref AbilityRallyState RallyState => ref (Member.Entity is { } rallyMember ? ref rallyMember.Rally : ref _unattached.Rally);
    internal ref AbilityGoldMineState GoldMineState => ref (Member.Entity is { } mineMember ? ref mineMember.GoldMine : ref _unattached.GoldMine);

    public int CommandInstanceId
    {
        get => Member.Entity is { } m1 ? m1.CommandInstanceId : _unattached.CommandInstanceId;
        internal set { if (Member.Entity is { } m1) m1.CommandInstanceId = value; else _unattached.CommandInstanceId = value; }
    }
    // Registration is independent of command-card identity. Removal cancels
    // pending dispatch; reattaching the same object creates a new registration.
    internal AbilityContainer? AttachedContainer { get => _unattached.AttachedContainer; set => _unattached.AttachedContainer = value; }
    internal long AttachmentVersion
    {
        get => Member.Entity is { } m2 ? m2.AttachmentVersion : _unattached.AttachmentVersion;
        set { if (Member.Entity is { } m2) m2.AttachmentVersion = value; else _unattached.AttachmentVersion = value; }
    }
    internal long InitializedAttachmentVersion
    {
        get => Member.Entity is { } m3 ? m3.InitializedAttachmentVersion : _unattached.InitializedAttachmentVersion;
        set { if (Member.Entity is { } m3) m3.InitializedAttachmentVersion = value; else _unattached.InitializedAttachmentVersion = value; }
    }
    internal long LastTickStep
    {
        get => Member.Entity is { } m4 ? m4.LastTickStep : _unattached.LastTickStep;
        set { if (Member.Entity is { } m4) m4.LastTickStep = value; else _unattached.LastTickStep = value; }
    }
    internal AbilityContainer.CombatAlarmLink CombatAlarmNext { get => _unattached.CombatAlarmNext; set => _unattached.CombatAlarmNext = value; }
    internal int ScriptHideCount
    {
        get => Member.Entity is { } hide ? hide.ScriptHideCount : _unattached.ScriptHideCount;
        set { if (Member.Entity is { } hide) hide.ScriptHideCount = value; else _unattached.ScriptHideCount = value; }
    }
    public bool HiddenFromCommandCard => ScriptHideCount > 0;
    public bool NativeCommandProviderEmpty { get => _unattached.NativeCommandProviderEmpty; protected set => _unattached.NativeCommandProviderEmpty = value; }

    public string ContainerRawcode { get => _unattached.ContainerRawcode; set => _unattached.ContainerRawcode = value; }
    public Ability ContainerAbility { get => _unattached.ContainerAbility; set => _unattached.ContainerAbility = value; }
    /// <summary>
    /// 该能力由**哪个物品**授予; null = 单位自身的能力(英雄技能/普通单位的原生技能)。
    ///
    /// ★ 类型是 object 而不是具体物品引用: Sim 层(本文件所在的 Src)不反向依赖
    ///   Jass 宿主层的物品句柄类型, 而"判断有没有来源物 / 是不是这个物品"
    ///   只需要引用相等就够了。
    ///
    /// ★ 为什么不能用布尔: 旧字段 <c>GrantedByItem</c>(bool) 的字段名是"由物品授予",
    ///   可赋值点只在装配路径的被动分支(主动分支在那之前就被 continue 掉了),
    ///   于是它的真实含义<b>退化成"被动物品能力"</b>。后人按字段名去理解必然改错 ——
    ///   这是"回退-修复-回退三十轮"的人因根源。改为记录来源物本身之后,
    ///   命令卡/学习页/AI 一律只问"有没有来源物", 与"是主动还是被动"彻底解耦,
    ///   结构上不可能再出现两边判定不一致。
    /// </summary>
    public object SourceItem
    {
        get => Member.Entity is { } item ? item.SourceItem : _unattached.SourceItem;
        set { if (Member.Entity is { } item) item.SourceItem = value; else _unattached.SourceItem = value; }
    }
    public bool GrantedByItem => SourceItem != null;
    public ET.OpenWC3.Game.War3TypeData ObjectData { get => _unattached.ObjectData; internal set => _unattached.ObjectData = value; }
    public string DisplayName => ObjectData.GetString("Name",
        ObjectData.GetString("EditorName", Name)) ?? Name;
    public string OrderId { get => _unattached.OrderId; set => _unattached.OrderId = value; }
    public string Hotkey { get => _unattached.Hotkey; set => _unattached.Hotkey = value; }
    public float Cooldown
    {
        get => Member.Entity is { } cd ? cd.Cooldown : _unattached.Cooldown;
        set { if (Member.Entity is { } cd) cd.Cooldown = value; else _unattached.Cooldown = value; }
    }
    public float CdRemaining
    {
        get => Member.Entity is { } cd ? cd.CooldownRemaining : _unattached.CooldownRemaining;
        set { if (Member.Entity is { } cd) cd.CooldownRemaining = value; else _unattached.CooldownRemaining = value; }
    }
    public float ManaCost
    {
        get => Member.Entity is { } cd ? cd.ManaCost : _unattached.ManaCost;
        set { if (Member.Entity is { } cd) cd.ManaCost = value; else _unattached.ManaCost = value; }
    }
    public float CastRange { get => _unattached.CastRange; set => _unattached.CastRange = value; }
    // 物编 Targets/targs/atar 的逐级目标规则。专用技能仍可叠加自己的
    // 语义校验，但不能绕过地图配置中的 self/notself、阵营和单位分类。
    public TargetFlags ConfiguredTargets { get => _unattached.ConfiguredTargets; internal set => _unattached.ConfiguredTargets = value; }
    public bool HasConfiguredTargets { get => _unattached.HasConfiguredTargets; internal set => _unattached.HasConfiguredTargets = value; }
    public float ConfiguredAreaOfEffect { get => _unattached.ConfiguredAreaOfEffect; internal set => _unattached.ConfiguredAreaOfEffect = value; }
    public IReadOnlyList<string> BuffRawcodes { get => _unattached.BuffRawcodes; internal set => _unattached.BuffRawcodes = value; }
    public IReadOnlyList<string> CasterArts { get => _unattached.CasterArts; internal set => _unattached.CasterArts = value; }
    public IReadOnlyList<string> TargetArts { get => _unattached.TargetArts; internal set => _unattached.TargetArts = value; }
    // Persistent attachments can have independent lifecycles (Sphere orbs).
    public IReadOnlyList<string> LightningEffects { get => _unattached.LightningEffects; internal set => _unattached.LightningEffects = value; }
    public bool HasPersistentTargetArts { get => _unattached.HasPersistentTargetArts; protected set => _unattached.HasPersistentTargetArts = value; }
    internal void SetPersistentTargetArts(bool v)=>HasPersistentTargetArts=v;
    public bool HasPersistentCasterArts { get => _unattached.HasPersistentCasterArts; protected set => _unattached.HasPersistentCasterArts = value; }
    public IReadOnlyList<string> CasterAttachments { get => _unattached.CasterAttachments; internal set => _unattached.CasterAttachments = value; }
    public IReadOnlyList<string> TargetAttachments { get => _unattached.TargetAttachments; internal set => _unattached.TargetAttachments = value; }
    public IReadOnlyList<string> EffectAttachments { get => _unattached.EffectAttachments; internal set => _unattached.EffectAttachments = value; }
    public IReadOnlyList<string> SpecialAttachments { get => _unattached.SpecialAttachments; internal set => _unattached.SpecialAttachments = value; }
    public IReadOnlyList<string> SpecialArts { get => _unattached.SpecialArts; internal set => _unattached.SpecialArts = value; }
    public IReadOnlyList<string> EffectArts { get => _unattached.EffectArts; internal set => _unattached.EffectArts = value; }
    public IReadOnlyList<string> AreaEffectArts { get => _unattached.AreaEffectArts; internal set => _unattached.AreaEffectArts = value; }
    public IReadOnlyList<string> RuntimePreloadArts => AbilityValueDispatch.RuntimePreloadArts(this);
    public bool HasPersistentSpecialArts { get => _unattached.HasPersistentSpecialArts; internal set => _unattached.HasPersistentSpecialArts = value; }
    public string MissileArt { get => _unattached.MissileArt; internal set => _unattached.MissileArt = value; }
    public float MissileSpeed { get => _unattached.MissileSpeed; internal set => _unattached.MissileSpeed = value; }
    public float MissileArc { get => _unattached.MissileArc; internal set => _unattached.MissileArc = value; }
    public bool MissileHoming { get => _unattached.MissileHoming; internal set => _unattached.MissileHoming = value; }
    internal string _castAnimationPrimaryTag { get => _unattached._castAnimationPrimaryTag; set => _unattached._castAnimationPrimaryTag = value; }
    internal IReadOnlyList<string> _castAnimationSecondaryTags { get => _unattached._castAnimationSecondaryTags; set => _unattached._castAnimationSecondaryTags = value; }
    internal bool _castAnimationOverridden { get => _unattached._castAnimationOverridden; set => _unattached._castAnimationOverridden = value; }
    public string CastAnimationPrimaryTag => _castAnimationPrimaryTag;
    public IReadOnlyList<string> CastAnimationSecondaryTags => _castAnimationSecondaryTags;
    protected void OverrideCastAnimation(string primary, IReadOnlyList<string> secondary)
    {
        _castAnimationOverridden = true;
        _castAnimationPrimaryTag = primary;
        _castAnimationSecondaryTags = secondary;
    }
    public string CasterAttachment { get => _unattached.CasterAttachment; internal set => _unattached.CasterAttachment = value; }
    public string TargetAttachment { get => _unattached.TargetAttachment; internal set => _unattached.TargetAttachment = value; }
    public string EffectAttachment { get => _unattached.EffectAttachment; internal set => _unattached.EffectAttachment = value; }
    public string SpecialAttachment { get => _unattached.SpecialAttachment; internal set => _unattached.SpecialAttachment = value; }

    internal void StashMemberState(AbilityAspect member)
    {
        _unattached.Level = member.Level;
        _unattached.Cast = member.Cast;
        _unattached.Buff = member.Buff;
        _unattached.SourceItem = member.SourceItem;
        _unattached.Cooldown = member.Cooldown;
        _unattached.CooldownRemaining = member.CooldownRemaining;
        _unattached.ManaCost = member.ManaCost;
        _unattached.AutoCastActive = member.AutoCastActive;
        _unattached.NextAutoCastScan = member.NextAutoCastScan;
        _unattached.PermanentReferenceCount = member.PermanentReferenceCount;
        _unattached.IsTechTreeLocked = member.IsTechTreeLocked;
        _unattached.ObjectsSource = member.ObjectsSource;
        if (this is ObjectDataAbility attackAbility && attackAbility.AttackAbilityMarker) _unattached.Attack = member.Attack;
        if (this is ObjectDataAbility moveAbility && moveAbility.MoveAbilityMarker) _unattached.Move = member.Move;
        if (this is ObjectDataAbility warpAbility && warpAbility.WarpAbilityMarker) _unattached.Warp = member.Warp;
        if (this is ObjectDataAbility rallyAbility && rallyAbility.RallyAbilityMarker) _unattached.Rally = member.Rally;
        if (this is ObjectDataAbility goldMineAbility && goldMineAbility.GoldMineAbilityMarker) _unattached.GoldMine = member.GoldMine;
        if (this is ObjectDataAbility)
        {
            _unattached.HardenedSkinAttempt = member.HardenedSkinAttempt;
            _unattached.ChaosApplied = member.ChaosApplied;
            _unattached.ExhumeElapsed = member.ExhumeElapsed;
            _unattached.LastPlacedMine = member.LastPlacedMine;
            _unattached.TornadoRemaining = member.TornadoRemaining;
            _unattached.TornadoSummoned = member.TornadoSummoned;
            _unattached.Volcano = member.Volcano;
            _unattached.CannibalizeRemaining = member.CannibalizeRemaining;
            _unattached.MoonGlaiveWeapons = member.MoonGlaiveWeapons;
            _unattached.FrostNovaReactionTick = member.FrostNovaReactionTick;
            _unattached.GoldMineDepletionMarker = member.GoldMineDepletionMarker;
            _unattached.ClusterRocketsEffect = member.ClusterRocketsEffect;
            _unattached.ClusterRocketsAreaArt = member.ClusterRocketsAreaArt;
            _unattached.DevourDamageClock = member.DevourDamageClock;
            _unattached.TranquilityRegenMarker = member.TranquilityRegenMarker;
            _unattached.TranquilityRegenRate = member.TranquilityRegenRate;
            _unattached.FlamingArrowsManualCommand = member.FlamingArrowsManualCommand;
            _unattached.ColdArrowsManualCommand = member.ColdArrowsManualCommand;
            _unattached.OrbOfAnnihilationManualCommand = member.OrbOfAnnihilationManualCommand;
            _unattached.DarkPortalOpening = member.DarkPortalOpening;
            _unattached.RainOfChaosInferno = member.RainOfChaosInferno;
            _unattached.RainOfChaosActiveRain = member.RainOfChaosActiveRain;
            _unattached.RainOfChaosEndAt = member.RainOfChaosEndAt;
            _unattached.MassTeleportDestination = member.MassTeleportDestination;
            _unattached.MassTeleportRemaining = member.MassTeleportRemaining;
            _unattached.MassTeleportDestinationLocked = member.MassTeleportDestinationLocked;
            _unattached.DispelMagicArea = member.DispelMagicArea;
            _unattached.HarvestInterval = member.HarvestInterval;
            _unattached.HarvestRadius = member.HarvestRadius;
            _unattached.HarvestsGold = member.HarvestsGold;
            _unattached.PendingGold = member.PendingGold;
            _unattached.PendingLumber = member.PendingLumber;
            _unattached.DetectionRevealed = member.DetectionRevealed;
            _unattached.DetectionPlayer = member.DetectionPlayer;
            _unattached.PlagueAuraTimer = member.PlagueAuraTimer;
            _unattached.RainOfFireTargetPoint = member.RainOfFireTargetPoint;
            _unattached.RainOfFireRain = member.RainOfFireRain;
            _unattached.MagicLeashCasterBuff = member.MagicLeashCasterBuff;
            _unattached.MagicLeashTargetBuff = member.MagicLeashTargetBuff;
            _unattached.MagicLeashTarget = member.MagicLeashTarget;
            _unattached.MagicLeashBeam = member.MagicLeashBeam;
            _unattached.MagicLeashRemaining = member.MagicLeashRemaining;
            _unattached.MagicLeashDamageTimer = member.MagicLeashDamageTimer;
            _unattached.PhoenixFireRemaining = member.PhoenixFireRemaining;
            _unattached.BlackArrowManualCommand = member.BlackArrowManualCommand;
            _unattached.ManaFlareBuff = member.ManaFlareBuff;
            _unattached.PocketFactoryProductionMarker = member.PocketFactoryProductionMarker;
            _unattached.PocketFactoryUnitId = member.PocketFactoryUnitId;
            _unattached.PocketFactoryIntervalTicks = member.PocketFactoryIntervalTicks;
            _unattached.PocketFactorySpawnDuration = member.PocketFactorySpawnDuration;
            _unattached.PocketFactoryLeashRange = member.PocketFactoryLeashRange;
            _unattached.PocketFactoryProducedCount = member.PocketFactoryProducedCount;
            _unattached.StasisTrapTriggerMarker = member.StasisTrapTriggerMarker;
            _unattached.StasisTrapSource = member.StasisTrapSource;
            _unattached.StasisTrapActivation = member.StasisTrapActivation;
            _unattached.StasisTrapDetection = member.StasisTrapDetection;
            _unattached.StasisTrapRadius = member.StasisTrapRadius;
            _unattached.StasisTrapNormalDuration = member.StasisTrapNormalDuration;
            _unattached.StasisTrapHeroDuration = member.StasisTrapHeroDuration;
            _unattached.StasisTrapTargets = member.StasisTrapTargets;
            _unattached.StasisTrapArmedTick = member.StasisTrapArmedTick;
            _unattached.StasisTrapDetonateTick = member.StasisTrapDetonateTick;
            _unattached.StasisTrapFinished = member.StasisTrapFinished;
            _unattached.StasisTrapInvisible = member.StasisTrapInvisible;
            _unattached.UnstableConcoctionInFlight = member.UnstableConcoctionInFlight;
            _unattached.WanderArmed = member.WanderArmed;
            _unattached.WanderRemaining = member.WanderRemaining;
            _unattached.AttributeModHero = member.AttributeModHero;
            _unattached.DarkSummoningTransfers = member.DarkSummoningTransfers;
            _unattached.DarkSummoningMaxUnits = member.DarkSummoningMaxUnits;
            _unattached.HealingSprayCenter = member.HealingSprayCenter;
            _unattached.HealingSprayNextWaveTick = member.HealingSprayNextWaveTick;
            _unattached.HealingSprayCompletedWaves = member.HealingSprayCompletedWaves;
            _unattached.PoisonArrowsPrepaidTarget = member.PoisonArrowsPrepaidTarget;
            _unattached.VenomSpearSlowPoisonStacking = member.VenomSpearSlowPoisonStacking;
            _unattached.IncineratePrepaidTarget = member.IncineratePrepaidTarget;
            _unattached.HexTransformationTypeId = member.HexTransformationTypeId;
            _unattached.OrbAttackMarker = member.OrbAttackMarker;
            _unattached.OrbAttackKind = member.OrbAttackKind;
            _unattached.AttackModOrbMarker = member.AttackModOrbMarker;
            _unattached.PhoenixEggAbilityMarker = member.PhoenixEggAbilityMarker;
            _unattached.PhoenixEggMorphPending = member.PhoenixEggMorphPending;
            _unattached.PhoenixEggMorphPauseApplied = member.PhoenixEggMorphPauseApplied;
            _unattached.PhoenixEggDismissed = member.PhoenixEggDismissed;
            _unattached.PhoenixEggSummoner = member.PhoenixEggSummoner;
            _unattached.GoldMineOverlayMarker = member.GoldMineOverlayMarker;
            _unattached.GoldMineOverlayNeutralPlayerId = member.GoldMineOverlayNeutralPlayerId;
            _unattached.GoldMineOverlayNeutralTeam = member.GoldMineOverlayNeutralTeam;
            _unattached.GoldMineOverlayNeutralPathing = member.GoldMineOverlayNeutralPathing;
            _unattached.GoldMineOverlayPosition = member.GoldMineOverlayPosition;
            _unattached.GoldMineOverlayFacing = member.GoldMineOverlayFacing;
            _unattached.GoldMineOverlaySnapshotResources = member.GoldMineOverlaySnapshotResources;
            _unattached.GoldMineOverlayNeutralType = member.GoldMineOverlayNeutralType;
            _unattached.GoldMineOverlaySource = member.GoldMineOverlaySource;
            _unattached.GoldMineOverlayWorld = member.GoldMineOverlayWorld;
            _unattached.GoldMineOverlayOverlay = member.GoldMineOverlayOverlay;
            _unattached.LavaSpawnSplitMarker = member.LavaSpawnSplitMarker;
            _unattached.LavaSplitDelay = member.LavaSplitDelay;
            _unattached.LavaSplitAttackCount = member.LavaSplitAttackCount;
            _unattached.LavaSplitHpFactor = member.LavaSplitHpFactor;
            _unattached.LavaSplitDurationBonus = member.LavaSplitDurationBonus;
            _unattached.LavaSplitGenerations = member.LavaSplitGenerations;
            _unattached.LavaSplitDistance = member.LavaSplitDistance;
            _unattached.LavaSplitMissile = member.LavaSplitMissile;
            _unattached.LavaSplitTargets = member.LavaSplitTargets;
            _unattached.LavaSplitInitialGenerations = member.LavaSplitInitialGenerations;
            _unattached.CoupleAbilityMarker = member.CoupleAbilityMarker;
            _unattached.CargoHoldAbilityMarker = member.CargoHoldAbilityMarker;
            _unattached.CargoLoadAbilityMarker = member.CargoLoadAbilityMarker;
            _unattached.CargoDropAbilityMarker = member.CargoDropAbilityMarker;
            _unattached.CargoDropInstant = member.CargoDropInstant;
            _unattached.MeatCargoAbilityMarker = member.MeatCargoAbilityMarker;
            _unattached.MeatLoadAbilityMarker = member.MeatLoadAbilityMarker;
            _unattached.MeatDropAbilityMarker = member.MeatDropAbilityMarker;
            _unattached.MeatCargoCorpseEntries = member.MeatCargoCorpseEntries;
            _unattached.SpellBookAbilityMarker = member.SpellBookAbilityMarker;
            _unattached.SpellBookCreatedChildren = member.SpellBookCreatedChildren;
            _unattached.LocustSwarmAbilityMarker = member.LocustSwarmAbilityMarker;
            _unattached.LocustSwarmAgentMarker = member.LocustSwarmAgentMarker;
            _unattached.LocustSwarmAgentSource = member.LocustSwarmAgentSource;
            _unattached.LocustSwarmAgentCaster = member.LocustSwarmAgentCaster;
            _unattached.LocustSwarmAgentFactor = member.LocustSwarmAgentFactor;
            _unattached.LocustSwarmAgentThreshold = member.LocustSwarmAgentThreshold;
            _unattached.LocustSwarmAgentArea = member.LocustSwarmAgentArea;
            _unattached.LocustSwarmAgentMaximumUnitsPerTarget = member.LocustSwarmAgentMaximumUnitsPerTarget;
            _unattached.StormBoltAbilityMarker = member.StormBoltAbilityMarker;
            _unattached.BlizzardAbilityMarker = member.BlizzardAbilityMarker;
            _unattached.ChannelAbilityMarker = member.ChannelAbilityMarker;
            _unattached.AlternateFormAbilityMarker = member.AlternateFormAbilityMarker;
            _unattached.RoboGoblinAbilityMarker = member.RoboGoblinAbilityMarker;
            _unattached.AlternateFormBaseCode = member.AlternateFormBaseCode;
            _unattached.AlternateFormReverseScanRemaining = member.AlternateFormReverseScanRemaining;
            _unattached.AlternateFormUndeadScanRemaining = member.AlternateFormUndeadScanRemaining;
            _unattached.AlternateFormStoneRegen = member.AlternateFormStoneRegen;
            _unattached.AlternateFormCorporealScanRemaining = member.AlternateFormCorporealScanRemaining;
            _unattached.AlternateFormBurrowInvisible = member.AlternateFormBurrowInvisible;
            _unattached.AlternateFormStoneImmune = member.AlternateFormStoneImmune;
            _unattached.AlternateFormRestSnared = member.AlternateFormRestSnared;
            _unattached.AlternateFormCorporealEthereal = member.AlternateFormCorporealEthereal;
            _unattached.RoboGoblinHero = member.RoboGoblinHero;
            _unattached.RoboGoblinStrengthValue = member.RoboGoblinStrengthValue;
            _unattached.RoboGoblinArmorValue = member.RoboGoblinArmorValue;
            _unattached.FanOfKnivesAbilityMarker = member.FanOfKnivesAbilityMarker;
            _unattached.SummonAbilityMarker = member.SummonAbilityMarker;
            _unattached.SummonBaseCode = member.SummonBaseCode;
            _unattached.SummonActiveSummons = member.SummonActiveSummons;
            _unattached.MilitiaAbilityMarker = member.MilitiaAbilityMarker;
            _unattached.CallToArmsAbilityMarker = member.CallToArmsAbilityMarker;
            _unattached.CallToArmsActive = member.CallToArmsActive;
            _unattached.RootAbilityMarker = member.RootAbilityMarker;
            _unattached.RootTransitioning = member.RootTransitioning;
            _unattached.MonsoonAbilityMarker = member.MonsoonAbilityMarker;
            _unattached.MonsoonDrainAbilityMarker = member.MonsoonDrainAbilityMarker;
            _unattached.StarfallDrainAbilityMarker = member.StarfallDrainAbilityMarker;
            _unattached.MonsoonPoint = member.MonsoonPoint;
            _unattached.MonsoonRemaining = member.MonsoonRemaining;
            _unattached.MonsoonRain = member.MonsoonRain;
            _unattached.MonsoonNextReactionTick = member.MonsoonNextReactionTick;
            _unattached.MonsoonRecipients = member.MonsoonRecipients;
            _unattached.MonsoonSeen = member.MonsoonSeen;
            _unattached.MonsoonData = member.MonsoonData;
            _unattached.MonsoonRadius = member.MonsoonRadius;
            _unattached.MonsoonLightningEffects = member.MonsoonLightningEffects;
            _unattached.MonsoonDrainMonsoon = member.MonsoonDrainMonsoon;
            _unattached.MonsoonDrainSource = member.MonsoonDrainSource;
            _unattached.MonsoonDrainDamage = member.MonsoonDrainDamage;
            _unattached.MonsoonDrainInitial = member.MonsoonDrainInitial;
            _unattached.EvasionAbilityMarker = member.EvasionAbilityMarker;
            _unattached.VampiricOrbAbilityMarker = member.VampiricOrbAbilityMarker;
            _unattached.VampiricOrbAmount = member.VampiricOrbAmount;
            _unattached.BlinkAbilityMarker = member.BlinkAbilityMarker;
            _unattached.BerserkAbilityMarker = member.BerserkAbilityMarker;
            _unattached.CharmAbilityMarker = member.CharmAbilityMarker;
            _unattached.CharmMaximumCreepLevel = member.CharmMaximumCreepLevel;
            _unattached.HolyLightAbilityMarker = member.HolyLightAbilityMarker;
            _unattached.HolyLightHealAmount = member.HolyLightHealAmount;
            _unattached.ChainLightningAbilityMarker = member.ChainLightningAbilityMarker;
            _unattached.ChainLightningDamage = member.ChainLightningDamage;
            _unattached.ChainLightningTargetCount = member.ChainLightningTargetCount;
            _unattached.ChainLightningDamageReduction = member.ChainLightningDamageReduction;
            _unattached.ChainLightningJumpRange = member.ChainLightningJumpRange;
            _unattached.CriticalStrikeAbilityMarker = member.CriticalStrikeAbilityMarker;
            _unattached.SilenceAbilityMarker = member.SilenceAbilityMarker;
            _unattached.SilenceAreaOfEffect = member.SilenceAreaOfEffect;
            _unattached.SilenceDurationValue = member.SilenceDurationValue;
            _unattached.BloodlustAbilityMarker = member.BloodlustAbilityMarker;
            _unattached.WhirlWindAbilityMarker = member.WhirlWindAbilityMarker;
            _unattached.WhirlWindDamagePerSecond = member.WhirlWindDamagePerSecond;
            _unattached.WhirlWindAreaOfEffect = member.WhirlWindAreaOfEffect;
            _unattached.WhirlWindBuffDuration = member.WhirlWindBuffDuration;
            _unattached.ImmolationAbilityMarker = member.ImmolationAbilityMarker;
            _unattached.ImmolationActive = member.ImmolationActive;
            _unattached.ImmolationTickAcc = member.ImmolationTickAcc;
            _unattached.ImmolationManaAcc = member.ImmolationManaAcc;
            _unattached.ImmolationDamagePerInterval = member.ImmolationDamagePerInterval;
            _unattached.ImmolationManaDrainedPerSecond = member.ImmolationManaDrainedPerSecond;
            _unattached.ImmolationAreaOfEffect = member.ImmolationAreaOfEffect;
            _unattached.AvatarAbilityMarker = member.AvatarAbilityMarker;
            _unattached.AvatarBuffObjectData = member.AvatarBuffObjectData;
            _unattached.AvatarUseMagicImmunityCleanup = member.AvatarUseMagicImmunityCleanup;
            _unattached.AvatarBuffDuration = member.AvatarBuffDuration;
            _unattached.AvatarDamageBonus = member.AvatarDamageBonus;
            _unattached.AvatarArmorBonus = member.AvatarArmorBonus;
            _unattached.AvatarHitPointBonus = member.AvatarHitPointBonus;
            _unattached.FarSightAbilityMarker = member.FarSightAbilityMarker;
            _unattached.FingerOfDeathAbilityMarker = member.FingerOfDeathAbilityMarker;
            _unattached.SoulPreservationAbilityMarker = member.SoulPreservationAbilityMarker;
            _unattached.SoulPreservationBuffData = member.SoulPreservationBuffData;
            _unattached.SoulPreservationUseMagicImmunityCleanup = member.SoulPreservationUseMagicImmunityCleanup;
            _unattached.DarkConversionAbilityMarker = member.DarkConversionAbilityMarker;
            _unattached.GoldMineAbilityMarker = member.GoldMineAbilityMarker;
            _unattached.GoldMinePossessedMarker = member.GoldMinePossessedMarker;
            _unattached.SleepAlwaysAbilityMarker = member.SleepAlwaysAbilityMarker;
            _unattached.CreepSleepAbilityMarker = member.CreepSleepAbilityMarker;
            _unattached.WarpAbilityMarker = member.WarpAbilityMarker;
            _unattached.RallyAbilityMarker = member.RallyAbilityMarker;
            _unattached.ConstructionAbilityMarker = member.ConstructionAbilityMarker;
            _unattached.HeroAbilityMarker = member.HeroAbilityMarker;
            _unattached.AttackAbilityMarker = member.AttackAbilityMarker;
            _unattached.MoveAbilityMarker = member.MoveAbilityMarker;
        }
        if (this is ObjectDataBuff buff) buff.StashExpireTick(member.ExpireTick);
    }

    internal void ClearLevelNumbers()
    {
        if (Member.Entity is not { } aspect) return;
        aspect.LevelNumbers.Clear();
        aspect.LevelTargets.Clear();
    }

    public int Level
    {
        get => Member.Entity is { } lv ? lv.Level : _unattached.Level;
        set { if (Member.Entity is { } lv) lv.Level = value; else _unattached.Level = value; }
    }
    public int ReactionNextTick { get => CastState.ReactionNextTick; set => CastState.ReactionNextTick = value; }
    public int MaxLevel { get => _unattached.MaxLevel; set => _unattached.MaxLevel = value; }
    public bool Learnable { get => _unattached.Learnable; set => _unattached.Learnable = value; } // 需消耗技能点学习
    // DOO 预放单位可以指定自动施法默认开启。具体自动施法行为仍由支持该模式的
    // 技能消费此状态；普通技能保留该值但不会因此自行施放。
    // 打开开关等价于 Game.dll OnAutoCastOn 踢 0xd01c2: 立即排一次扫描。
    public bool AutoCastActive
    {
        get => Member.Entity is { } m ? m.AutoCastActive : _unattached.AutoCastActive;
        set
        {
            if (AutoCastActive == value) return;
            if (Member.Entity is { } m) m.AutoCastActive = value;
            else _unattached.AutoCastActive = value;
            if (value) NextAutoCastScan = 0f;
        }
    }
    internal float NextAutoCastScan
    {
        get => Member.Entity is { } m ? m.NextAutoCastScan : _unattached.NextAutoCastScan;
        set { if (Member.Entity is { } m) m.NextAutoCastScan = value; else _unattached.NextAutoCastScan = value; }
    }
    internal const float AutoCastIdleRetrySeconds=3f;
    internal const float AutoCastPostCastMinSeconds=1f;
    public bool SupportsAutoCast => CastState.AutoCastSupported;
    // A live modifier may suspend construction without pausing the unit's
    // whole update loop (the modifier must still tick and expire).
    public bool PausesConstruction { get => _unattached.PausesConstruction; protected set => _unattached.PausesConstruction = value; }
    // Combat autocasts may temporarily preempt movement/attack orders and resume them
    // after the cast. Worker maintenance abilities override this to remain idle-only.
    public bool AutoCastPreemptsOrders { get => _unattached.AutoCastPreemptsOrders; protected set => _unattached.AutoCastPreemptsOrders = value; }
    // 返回自动施法订单的目标。攻击法球只消费 AutoCastActive，不需要主动找目标。
    public bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point) =>
        AbilityAutoCastDispatch.TryAcquire(this, out target, out point);
    // Command semantics come from the native ability type, never its artwork.
    // RefreshLevelData updates this cached trait on binding and runtime edits.
    internal bool _nativePassive { get => CastState.NativePassive; set => CastState.NativePassive = value; }
    public bool IsPassive => CastState.PassiveKind switch
    {
        AbilityPassiveKind.Passive => true,
        AbilityPassiveKind.Castable => false,
        _ => _nativePassive,
    };
    public bool Ultimate { get => _unattached.Ultimate; set => _unattached.Ultimate = value; }  // 终极技能(需英雄 6 级)
    public Func<Ability,bool> Prereq { get => _unattached.Prereq; set => _unattached.Prereq = value; }
    public int PrereqLevel { get => _unattached.PrereqLevel; set => _unattached.PrereqLevel = value; }    // 前置所需等级
    // 3fa3b0 reads the first reqLevel from metadata; absent metadata returns 1.
    // This is not RequiredHeroLevel(rank), which clamps and adds level skips.



    // Order and spelling of the unlevelled names; the levelled lookup appends the
    // level index through War3FieldNames, matching the previous interpolation.


    internal int _disabled { get => CastState.Disabled; set => CastState.Disabled = value; }
    public bool IsDisabled => _disabled != 0;
    public bool HasDispelSourceLevel => AbilityDataSystem.HasDispelSourceLevel(this);
    public void AdjustScriptVisibility(bool hide) => AbilityDataSystem.AdjustScriptVisibility(this, hide);
    public void SetLevel(int target, int maxLevel) => AbilityDataSystem.SetLevel(this, target, maxLevel);
    internal void TickCooldown(float dt) => AbilityDataSystem.TickCooldown(this, dt);
    public static bool TryBlockIncomingSpell(UnitLegacy target, Ability incoming, System.Collections.Generic.IReadOnlyList<Ability> candidates)
        => AbilitySystem.TryBlockIncomingSpell(target, incoming, candidates);
    public int RequiredHeroLevel(int forLevel) => AbilityDataSystem.RequiredHeroLevel(this, forLevel);
    public bool IsDisabledExcept(AbilityDisableType ignored) => AbilityDataSystem.IsDisabledExcept(this, ignored);
    public void Disable(AbilityDisableType t) => AbilityDataSystem.Disable(this, t);
    public void Enable(AbilityDisableType t) => AbilityDataSystem.Enable(this, t);
    public void SetTechTreeLocked(bool locked) => AbilityDataSystem.SetTechTreeLocked(this, locked);

    public bool IsTechTreeLocked
    {
        get => Member.Entity is { } t ? t.IsTechTreeLocked : _unattached.IsTechTreeLocked;
        internal set { if (Member.Entity is { } t) t.IsTechTreeLocked = value; else _unattached.IsTechTreeLocked = value; }
    }
    public bool IsPlayerUnavailable => (_disabled & (int)AbilityDisableType.PlayerAvailability) != 0;
    // Player prohibition and research requirements independently stop passive dispatch.
    public bool IsRuntimeLocked => IsTechTreeLocked || IsPlayerUnavailable
        ||(_disabled&(int)AbilityDisableType.Illusion)!=0;





    // Independent native timers can remain active while unit control is paused.
    public bool TickRunsWhilePaused=>AbilityValueDispatch.TickRunsWhilePaused(this);
    // Cooldown has its own native timer; control suspension must not run the
    // rest of a spell's periodic effects just to advance that timer.

    // Game.dll 470310 probes tiers 1..4 before committing life exhaustion.
    // 单位开始普攻或法术生效时广播给同单位技能。永久隐身用它只移除
    // 自己贡献的 Invisible 计数，Spell Book 用它同步内部技能冷却。
    public void OnOwnerActionStarted() => AbilityDispatchSystem.OnOwnerActionStarted(this);
    public void OnOwnerAbilityCast(Ability ability) => AbilityDispatchSystem.OnOwnerAbilityCast(this, ability);

    // CAbilitySpell +3C4=41DC30: magic effect and forward cast direction.
    // 目标单位在 SpellEffect 事件已发出、实际效果结算前获得一次拦截机会。
    // Spell Shield 用它消费冷却并阻止敌方法术；JASS 仍能观察到施法事件。
    public bool TryBlockIncomingAbility(Ability ability) => AbilityDispatchSystem.TryBlockIncomingAbility(this, ability);
    public int IncomingSpellBlockPriority { get => _unattached.IncomingSpellBlockPriority; protected set => _unattached.IncomingSpellBlockPriority = value; }
    public bool ChecksSpellBlockOnImpact { get => _unattached.ChecksSpellBlockOnImpact; protected set => _unattached.ChecksSpellBlockOnImpact = value; }

    public bool ProvidesResistantSkin=>false;
    public bool IgnoresNativeMagicTargetRules=>false;
    public int NativeChannelTargetOptions => AbilityDispatchSystem.NativeChannelTargetOptions(this);
    protected bool _isPassiveOverride { get => _unattached._isPassiveOverride; set => _unattached._isPassiveOverride = value; }
    protected bool _intrinsicMorphPersistence { get => _unattached._intrinsicMorphPersistence; set => _unattached._intrinsicMorphPersistence = value; }
    protected int _incomingDamagePriority { get => _unattached._incomingDamagePriority; set => _unattached._incomingDamagePriority = value; }
    internal int HardenedSkinAttempt
    {
        get => Member.Entity is { } skinMember ? skinMember.HardenedSkinAttempt : _unattached.HardenedSkinAttempt;
        set { if (Member.Entity is { } skinMember) skinMember.HardenedSkinAttempt = value; else _unattached.HardenedSkinAttempt = value; }
    }
    internal ET.OpenWC3.Game.War3ObjectData ObjectsSource
    {
        get => Member.Entity is { } sourceMember ? sourceMember.ObjectsSource : _unattached.ObjectsSource;
        set { if (Member.Entity is { } sourceMember) sourceMember.ObjectsSource = value; else _unattached.ObjectsSource = value; }
    }
    internal bool ChaosApplied
    {
        get => Member.Entity is { } chaosMember ? chaosMember.ChaosApplied : _unattached.ChaosApplied;
        set { if (Member.Entity is { } chaosMember) chaosMember.ChaosApplied = value; else _unattached.ChaosApplied = value; }
    }
    internal float ExhumeElapsed
    {
        get => Member.Entity is { } exhumeMember ? exhumeMember.ExhumeElapsed : _unattached.ExhumeElapsed;
        set { if (Member.Entity is { } exhumeMember) exhumeMember.ExhumeElapsed = value; else _unattached.ExhumeElapsed = value; }
    }
    internal UnitLegacy LastPlacedMine
    {
        get => Member.Entity is { } mineMember ? mineMember.LastPlacedMine : _unattached.LastPlacedMine;
        set { if (Member.Entity is { } mineMember) mineMember.LastPlacedMine = value; else _unattached.LastPlacedMine = value; }
    }
    internal float TornadoRemaining
    {
        get => Member.Entity is { } tornadoMember ? tornadoMember.TornadoRemaining : _unattached.TornadoRemaining;
        set { if (Member.Entity is { } tornadoMember) tornadoMember.TornadoRemaining = value; else _unattached.TornadoRemaining = value; }
    }
    internal UnitLegacy TornadoSummoned
    {
        get => Member.Entity is { } tornadoMember ? tornadoMember.TornadoSummoned : _unattached.TornadoSummoned;
        set { if (Member.Entity is { } tornadoMember) tornadoMember.TornadoSummoned = value; else _unattached.TornadoSummoned = value; }
    }
    internal EntityRef<War3Volcano> VolcanoRef
    {
        get => Member.Entity is { } volcanoMember ? volcanoMember.Volcano : _unattached.Volcano;
        set { if (Member.Entity is { } volcanoMember) volcanoMember.Volcano = value; else _unattached.Volcano = value; }
    }
    public War3Volcano Volcano => VolcanoRef.Entity;
    internal float CannibalizeRemaining
    {
        get => Member.Entity is { } cannibalizeMember ? cannibalizeMember.CannibalizeRemaining : _unattached.CannibalizeRemaining;
        set { if (Member.Entity is { } cannibalizeMember) cannibalizeMember.CannibalizeRemaining = value; else _unattached.CannibalizeRemaining = value; }
    }
    internal Dictionary<int,(MissileKind kind,int count)> MoonGlaiveWeapons
    {
        get
        {
            if (Member.Entity is { } moonGlaiveMember) return moonGlaiveMember.MoonGlaiveWeapons ??= new();
            return _unattached.MoonGlaiveWeapons ??= new();
        }
    }
    internal int FrostNovaReactionTick
    {
        get => Member.Entity is { } frostNovaMember ? frostNovaMember.FrostNovaReactionTick : _unattached.FrostNovaReactionTick;
        set { if (Member.Entity is { } frostNovaMember) frostNovaMember.FrostNovaReactionTick = value; else _unattached.FrostNovaReactionTick = value; }
    }
    internal bool GoldMineDepletionMarker
    {
        get => Member.Entity is { } goldMineMember ? goldMineMember.GoldMineDepletionMarker : _unattached.GoldMineDepletionMarker;
        set { if (Member.Entity is { } goldMineMember) goldMineMember.GoldMineDepletionMarker = value; else _unattached.GoldMineDepletionMarker = value; }
    }
    internal EntityRef<War3ClusterRockets> ClusterRocketsEffect
    {
        get => Member.Entity is { } clusterRocketsMember ? clusterRocketsMember.ClusterRocketsEffect : _unattached.ClusterRocketsEffect;
        set { if (Member.Entity is { } clusterRocketsMember) clusterRocketsMember.ClusterRocketsEffect = value; else _unattached.ClusterRocketsEffect = value; }
    }
    internal EntityRef<War3SpecialEffect> ClusterRocketsAreaArt
    {
        get => Member.Entity is { } clusterRocketsArtMember ? clusterRocketsArtMember.ClusterRocketsAreaArt : _unattached.ClusterRocketsAreaArt;
        set { if (Member.Entity is { } clusterRocketsArtMember) clusterRocketsArtMember.ClusterRocketsAreaArt = value; else _unattached.ClusterRocketsAreaArt = value; }
    }
    internal float DevourDamageClock
    {
        get => Member.Entity is { } devourMember ? devourMember.DevourDamageClock : _unattached.DevourDamageClock;
        set { if (Member.Entity is { } devourMember) devourMember.DevourDamageClock = value; else _unattached.DevourDamageClock = value; }
    }
    internal bool TranquilityRegenMarker
    {
        get => Member.Entity is { } regenMember ? regenMember.TranquilityRegenMarker : _unattached.TranquilityRegenMarker;
        set { if (Member.Entity is { } regenMember) regenMember.TranquilityRegenMarker = value; else _unattached.TranquilityRegenMarker = value; }
    }
    internal float TranquilityRegenRate
    {
        get => Member.Entity is { } regenRateMember ? regenRateMember.TranquilityRegenRate : _unattached.TranquilityRegenRate;
        set { if (Member.Entity is { } regenRateMember) regenRateMember.TranquilityRegenRate = value; else _unattached.TranquilityRegenRate = value; }
    }
    internal COrderTarget FlamingArrowsManualCommand
    {
        get => Member.Entity is { } flamingMember ? flamingMember.FlamingArrowsManualCommand : _unattached.FlamingArrowsManualCommand;
        set { if (Member.Entity is { } flamingMember) flamingMember.FlamingArrowsManualCommand = value; else _unattached.FlamingArrowsManualCommand = value; }
    }
    internal COrderTarget ColdArrowsManualCommand
    {
        get => Member.Entity is { } coldArrowsMember ? coldArrowsMember.ColdArrowsManualCommand : _unattached.ColdArrowsManualCommand;
        set { if (Member.Entity is { } coldArrowsMember) coldArrowsMember.ColdArrowsManualCommand = value; else _unattached.ColdArrowsManualCommand = value; }
    }
    internal COrderTarget OrbOfAnnihilationManualCommand
    {
        get => Member.Entity is { } orbMember ? orbMember.OrbOfAnnihilationManualCommand : _unattached.OrbOfAnnihilationManualCommand;
        set { if (Member.Entity is { } orbMember) orbMember.OrbOfAnnihilationManualCommand = value; else _unattached.OrbOfAnnihilationManualCommand = value; }
    }
    internal EntityRef<War3DarkPortalOpening> DarkPortalOpening
    {
        get => Member.Entity is { } darkPortalMember ? darkPortalMember.DarkPortalOpening : _unattached.DarkPortalOpening;
        set { if (Member.Entity is { } darkPortalMember) darkPortalMember.DarkPortalOpening = value; else _unattached.DarkPortalOpening = value; }
    }
    internal ObjectDataAbility RainOfChaosInferno
    {
        get => Member.Entity is { } rainMember ? rainMember.RainOfChaosInferno : _unattached.RainOfChaosInferno;
        set { if (Member.Entity is { } rainMember) rainMember.RainOfChaosInferno = value; else _unattached.RainOfChaosInferno = value; }
    }
    internal EntityRef<War3RainOfChaos> RainOfChaosActiveRain
    {
        get => Member.Entity is { } rainRefMember ? rainRefMember.RainOfChaosActiveRain : _unattached.RainOfChaosActiveRain;
        set { if (Member.Entity is { } rainRefMember) rainRefMember.RainOfChaosActiveRain = value; else _unattached.RainOfChaosActiveRain = value; }
    }
    internal double RainOfChaosEndAt
    {
        get => Member.Entity is { } rainEndMember ? rainEndMember.RainOfChaosEndAt : _unattached.RainOfChaosEndAt;
        set { if (Member.Entity is { } rainEndMember) rainEndMember.RainOfChaosEndAt = value; else _unattached.RainOfChaosEndAt = value; }
    }
    internal UnitLegacy MassTeleportDestination
    {
        get => Member.Entity is { } teleportMember ? teleportMember.MassTeleportDestination : _unattached.MassTeleportDestination;
        set { if (Member.Entity is { } teleportMember) teleportMember.MassTeleportDestination = value; else _unattached.MassTeleportDestination = value; }
    }
    internal float MassTeleportRemaining
    {
        get => Member.Entity is { } teleportRemainingMember ? teleportRemainingMember.MassTeleportRemaining : _unattached.MassTeleportRemaining;
        set { if (Member.Entity is { } teleportRemainingMember) teleportRemainingMember.MassTeleportRemaining = value; else _unattached.MassTeleportRemaining = value; }
    }
    internal bool MassTeleportDestinationLocked
    {
        get => Member.Entity is { } teleportLockMember ? teleportLockMember.MassTeleportDestinationLocked : _unattached.MassTeleportDestinationLocked;
        set { if (Member.Entity is { } teleportLockMember) teleportLockMember.MassTeleportDestinationLocked = value; else _unattached.MassTeleportDestinationLocked = value; }
    }
    internal bool DispelMagicArea
    {
        get => Member.Entity is { } dispelMember ? dispelMember.DispelMagicArea : _unattached.DispelMagicArea;
        set { if (Member.Entity is { } dispelMember) dispelMember.DispelMagicArea = value; else _unattached.DispelMagicArea = value; }
    }
    internal float HarvestInterval
    {
        get => Member.Entity is { } harvestIntervalMember ? harvestIntervalMember.HarvestInterval : _unattached.HarvestInterval;
        set { if (Member.Entity is { } harvestIntervalMember) harvestIntervalMember.HarvestInterval = value; else _unattached.HarvestInterval = value; }
    }
    internal float HarvestRadius
    {
        get => Member.Entity is { } harvestRadiusMember ? harvestRadiusMember.HarvestRadius : _unattached.HarvestRadius;
        set { if (Member.Entity is { } harvestRadiusMember) harvestRadiusMember.HarvestRadius = value; else _unattached.HarvestRadius = value; }
    }
    internal bool HarvestsGold
    {
        get => Member.Entity is { } harvestGoldMember ? harvestGoldMember.HarvestsGold : _unattached.HarvestsGold;
        set { if (Member.Entity is { } harvestGoldMember) harvestGoldMember.HarvestsGold = value; else _unattached.HarvestsGold = value; }
    }
    internal int PendingGold
    {
        get => Member.Entity is { } pendingGoldMember ? pendingGoldMember.PendingGold : _unattached.PendingGold;
        set { if (Member.Entity is { } pendingGoldMember) pendingGoldMember.PendingGold = value; else _unattached.PendingGold = value; }
    }
    internal int PendingLumber
    {
        get => Member.Entity is { } pendingLumberMember ? pendingLumberMember.PendingLumber : _unattached.PendingLumber;
        set { if (Member.Entity is { } pendingLumberMember) pendingLumberMember.PendingLumber = value; else _unattached.PendingLumber = value; }
    }
    internal HashSet<UnitLegacy> DetectionRevealed
    {
        get => Member.Entity is { } detectRevealedMember ? detectRevealedMember.DetectionRevealed : _unattached.DetectionRevealed;
        set { if (Member.Entity is { } detectRevealedMember) detectRevealedMember.DetectionRevealed = value; else _unattached.DetectionRevealed = value; }
    }
    internal int DetectionPlayer
    {
        get => Member.Entity is { } detectPlayerMember ? detectPlayerMember.DetectionPlayer : _unattached.DetectionPlayer;
        set { if (Member.Entity is { } detectPlayerMember) detectPlayerMember.DetectionPlayer = value; else _unattached.DetectionPlayer = value; }
    }
    internal float PlagueAuraTimer
    {
        get => Member.Entity is { } plagueMember ? plagueMember.PlagueAuraTimer : _unattached.PlagueAuraTimer;
        set { if (Member.Entity is { } plagueMember) plagueMember.PlagueAuraTimer = value; else _unattached.PlagueAuraTimer = value; }
    }
    internal Vec2 RainOfFireTargetPoint
    {
        get => Member.Entity is { } rainTargetMember ? rainTargetMember.RainOfFireTargetPoint : _unattached.RainOfFireTargetPoint;
        set { if (Member.Entity is { } rainTargetMember) rainTargetMember.RainOfFireTargetPoint = value; else _unattached.RainOfFireTargetPoint = value; }
    }
    internal EntityRef<War3RainOfFire> RainOfFireRain
    {
        get => Member.Entity is { } rainEntityMember ? rainEntityMember.RainOfFireRain : _unattached.RainOfFireRain;
        set { if (Member.Entity is { } rainEntityMember) rainEntityMember.RainOfFireRain = value; else _unattached.RainOfFireRain = value; }
    }
    internal ObjectDataBuff MagicLeashCasterBuff
    {
        get => Member.Entity is { } leashCasterMember ? leashCasterMember.MagicLeashCasterBuff : _unattached.MagicLeashCasterBuff;
        set { if (Member.Entity is { } leashCasterMember) leashCasterMember.MagicLeashCasterBuff = value; else _unattached.MagicLeashCasterBuff = value; }
    }
    internal ObjectDataBuff MagicLeashTargetBuff
    {
        get => Member.Entity is { } leashTargetBuffMember ? leashTargetBuffMember.MagicLeashTargetBuff : _unattached.MagicLeashTargetBuff;
        set { if (Member.Entity is { } leashTargetBuffMember) leashTargetBuffMember.MagicLeashTargetBuff = value; else _unattached.MagicLeashTargetBuff = value; }
    }
    internal UnitLegacy MagicLeashTarget
    {
        get => Member.Entity is { } leashTargetMember ? leashTargetMember.MagicLeashTarget : _unattached.MagicLeashTarget;
        set { if (Member.Entity is { } leashTargetMember) leashTargetMember.MagicLeashTarget = value; else _unattached.MagicLeashTarget = value; }
    }
    internal EntityRef<War3ChainLightningBeam> MagicLeashBeam
    {
        get => Member.Entity is { } leashBeamMember ? leashBeamMember.MagicLeashBeam : _unattached.MagicLeashBeam;
        set { if (Member.Entity is { } leashBeamMember) leashBeamMember.MagicLeashBeam = value; else _unattached.MagicLeashBeam = value; }
    }
    internal double MagicLeashRemaining
    {
        get => Member.Entity is { } leashRemainingMember ? leashRemainingMember.MagicLeashRemaining : _unattached.MagicLeashRemaining;
        set { if (Member.Entity is { } leashRemainingMember) leashRemainingMember.MagicLeashRemaining = value; else _unattached.MagicLeashRemaining = value; }
    }
    internal double MagicLeashDamageTimer
    {
        get => Member.Entity is { } leashDamageMember ? leashDamageMember.MagicLeashDamageTimer : _unattached.MagicLeashDamageTimer;
        set { if (Member.Entity is { } leashDamageMember) leashDamageMember.MagicLeashDamageTimer = value; else _unattached.MagicLeashDamageTimer = value; }
    }
    internal float PhoenixFireRemaining
    {
        get => Member.Entity is { } phoenixFireMember ? phoenixFireMember.PhoenixFireRemaining : _unattached.PhoenixFireRemaining;
        set { if (Member.Entity is { } phoenixFireMember) phoenixFireMember.PhoenixFireRemaining = value; else _unattached.PhoenixFireRemaining = value; }
    }
    internal COrderTarget BlackArrowManualCommand
    {
        get => Member.Entity is { } blackArrowMember ? blackArrowMember.BlackArrowManualCommand : _unattached.BlackArrowManualCommand;
        set { if (Member.Entity is { } blackArrowMember) blackArrowMember.BlackArrowManualCommand = value; else _unattached.BlackArrowManualCommand = value; }
    }
    internal ObjectDataBuff ManaFlareBuff
    {
        get => Member.Entity is { } manaFlareMember ? manaFlareMember.ManaFlareBuff : _unattached.ManaFlareBuff;
        set { if (Member.Entity is { } manaFlareMember) manaFlareMember.ManaFlareBuff = value; else _unattached.ManaFlareBuff = value; }
    }
    internal Func<UnitLegacy,Vec2,Vec2?> TownPortalLandingResolver
    {
        get => _unattached.TownPortalLandingResolver;
        set => _unattached.TownPortalLandingResolver = value;
    }
    internal Action<bool> TownPortalCompleted
    {
        get => _unattached.TownPortalCompleted;
        set => _unattached.TownPortalCompleted = value;
    }
    internal bool PocketFactoryProductionMarker
    {
        get => Member.Entity is { } factoryMember ? factoryMember.PocketFactoryProductionMarker : _unattached.PocketFactoryProductionMarker;
        set { if (Member.Entity is { } factoryMember) factoryMember.PocketFactoryProductionMarker = value; else _unattached.PocketFactoryProductionMarker = value; }
    }
    internal string PocketFactoryUnitId
    {
        get => Member.Entity is { } factoryUnitMember ? factoryUnitMember.PocketFactoryUnitId : _unattached.PocketFactoryUnitId;
        set { if (Member.Entity is { } factoryUnitMember) factoryUnitMember.PocketFactoryUnitId = value; else _unattached.PocketFactoryUnitId = value; }
    }
    internal int PocketFactoryIntervalTicks
    {
        get => Member.Entity is { } factoryIntervalMember ? factoryIntervalMember.PocketFactoryIntervalTicks : _unattached.PocketFactoryIntervalTicks;
        set { if (Member.Entity is { } factoryIntervalMember) factoryIntervalMember.PocketFactoryIntervalTicks = value; else _unattached.PocketFactoryIntervalTicks = value; }
    }
    internal float PocketFactorySpawnDuration
    {
        get => Member.Entity is { } factoryDurationMember ? factoryDurationMember.PocketFactorySpawnDuration : _unattached.PocketFactorySpawnDuration;
        set { if (Member.Entity is { } factoryDurationMember) factoryDurationMember.PocketFactorySpawnDuration = value; else _unattached.PocketFactorySpawnDuration = value; }
    }
    internal float PocketFactoryLeashRange
    {
        get => Member.Entity is { } factoryLeashMember ? factoryLeashMember.PocketFactoryLeashRange : _unattached.PocketFactoryLeashRange;
        set { if (Member.Entity is { } factoryLeashMember) factoryLeashMember.PocketFactoryLeashRange = value; else _unattached.PocketFactoryLeashRange = value; }
    }
    internal int PocketFactoryProducedCount
    {
        get => Member.Entity is { } factoryCountMember ? factoryCountMember.PocketFactoryProducedCount : _unattached.PocketFactoryProducedCount;
        set { if (Member.Entity is { } factoryCountMember) factoryCountMember.PocketFactoryProducedCount = value; else _unattached.PocketFactoryProducedCount = value; }
    }
    internal bool StasisTrapTriggerMarker
    {
        get => Member.Entity is { } stasisMember ? stasisMember.StasisTrapTriggerMarker : _unattached.StasisTrapTriggerMarker;
        set { if (Member.Entity is { } stasisMember) stasisMember.StasisTrapTriggerMarker = value; else _unattached.StasisTrapTriggerMarker = value; }
    }
    internal Ability StasisTrapSource
    {
        get => Member.Entity is { } stasisSourceMember ? stasisSourceMember.StasisTrapSource : _unattached.StasisTrapSource;
        set { if (Member.Entity is { } stasisSourceMember) stasisSourceMember.StasisTrapSource = value; else _unattached.StasisTrapSource = value; }
    }
    internal float StasisTrapActivation
    {
        get => Member.Entity is { } stasisActivationMember ? stasisActivationMember.StasisTrapActivation : _unattached.StasisTrapActivation;
        set { if (Member.Entity is { } stasisActivationMember) stasisActivationMember.StasisTrapActivation = value; else _unattached.StasisTrapActivation = value; }
    }
    internal float StasisTrapDetection
    {
        get => Member.Entity is { } stasisDetectionMember ? stasisDetectionMember.StasisTrapDetection : _unattached.StasisTrapDetection;
        set { if (Member.Entity is { } stasisDetectionMember) stasisDetectionMember.StasisTrapDetection = value; else _unattached.StasisTrapDetection = value; }
    }
    internal float StasisTrapRadius
    {
        get => Member.Entity is { } stasisRadiusMember ? stasisRadiusMember.StasisTrapRadius : _unattached.StasisTrapRadius;
        set { if (Member.Entity is { } stasisRadiusMember) stasisRadiusMember.StasisTrapRadius = value; else _unattached.StasisTrapRadius = value; }
    }
    internal float StasisTrapNormalDuration
    {
        get => Member.Entity is { } stasisNormalMember ? stasisNormalMember.StasisTrapNormalDuration : _unattached.StasisTrapNormalDuration;
        set { if (Member.Entity is { } stasisNormalMember) stasisNormalMember.StasisTrapNormalDuration = value; else _unattached.StasisTrapNormalDuration = value; }
    }
    internal float StasisTrapHeroDuration
    {
        get => Member.Entity is { } stasisHeroMember ? stasisHeroMember.StasisTrapHeroDuration : _unattached.StasisTrapHeroDuration;
        set { if (Member.Entity is { } stasisHeroMember) stasisHeroMember.StasisTrapHeroDuration = value; else _unattached.StasisTrapHeroDuration = value; }
    }
    internal TargetFlags StasisTrapTargets
    {
        get => Member.Entity is { } stasisTargetsMember ? stasisTargetsMember.StasisTrapTargets : _unattached.StasisTrapTargets;
        set { if (Member.Entity is { } stasisTargetsMember) stasisTargetsMember.StasisTrapTargets = value; else _unattached.StasisTrapTargets = value; }
    }
    internal int StasisTrapArmedTick
    {
        get => Member.Entity is { } stasisArmedMember ? stasisArmedMember.StasisTrapArmedTick : _unattached.StasisTrapArmedTick;
        set { if (Member.Entity is { } stasisArmedMember) stasisArmedMember.StasisTrapArmedTick = value; else _unattached.StasisTrapArmedTick = value; }
    }
    internal int StasisTrapDetonateTick
    {
        get => Member.Entity is { } stasisDetonateMember ? stasisDetonateMember.StasisTrapDetonateTick : _unattached.StasisTrapDetonateTick;
        set { if (Member.Entity is { } stasisDetonateMember) stasisDetonateMember.StasisTrapDetonateTick = value; else _unattached.StasisTrapDetonateTick = value; }
    }
    internal bool StasisTrapFinished
    {
        get => Member.Entity is { } stasisFinishedMember ? stasisFinishedMember.StasisTrapFinished : _unattached.StasisTrapFinished;
        set { if (Member.Entity is { } stasisFinishedMember) stasisFinishedMember.StasisTrapFinished = value; else _unattached.StasisTrapFinished = value; }
    }
    internal bool StasisTrapInvisible
    {
        get => Member.Entity is { } stasisInvisibleMember ? stasisInvisibleMember.StasisTrapInvisible : _unattached.StasisTrapInvisible;
        set { if (Member.Entity is { } stasisInvisibleMember) stasisInvisibleMember.StasisTrapInvisible = value; else _unattached.StasisTrapInvisible = value; }
    }
    internal bool UnstableConcoctionInFlight
    {
        get => Member.Entity is { } concoctionMember ? concoctionMember.UnstableConcoctionInFlight : _unattached.UnstableConcoctionInFlight;
        set { if (Member.Entity is { } concoctionMember) concoctionMember.UnstableConcoctionInFlight = value; else _unattached.UnstableConcoctionInFlight = value; }
    }
    internal bool WanderArmed
    {
        get => Member.Entity is { } wanderMember ? wanderMember.WanderArmed : _unattached.WanderArmed;
        set { if (Member.Entity is { } wanderMember) wanderMember.WanderArmed = value; else _unattached.WanderArmed = value; }
    }
    internal float WanderRemaining
    {
        get => Member.Entity is { } wanderRemainingMember ? wanderRemainingMember.WanderRemaining : _unattached.WanderRemaining;
        set { if (Member.Entity is { } wanderRemainingMember) wanderRemainingMember.WanderRemaining = value; else _unattached.WanderRemaining = value; }
    }
    internal ObjectDataAbility AttributeModHero
    {
        get => Member.Entity is { } attributeModMember ? attributeModMember.AttributeModHero : _unattached.AttributeModHero;
        set { if (Member.Entity is { } attributeModMember) attributeModMember.AttributeModHero = value; else _unattached.AttributeModHero = value; }
    }
    internal List<EntityRef<War3DarkSummoningTransit>> DarkSummoningTransfers
    {
        get
        {
            if (Member.Entity is { } darkSummoningMember) return darkSummoningMember.DarkSummoningTransfers ??= new();
            return _unattached.DarkSummoningTransfers ??= new();
        }
    }
    internal int DarkSummoningMaxUnits
    {
        get => Member.Entity is { } darkSummoningMaxMember ? darkSummoningMaxMember.DarkSummoningMaxUnits : _unattached.DarkSummoningMaxUnits;
        set { if (Member.Entity is { } darkSummoningMaxMember) darkSummoningMaxMember.DarkSummoningMaxUnits = value; else _unattached.DarkSummoningMaxUnits = value; }
    }
    internal Vec2 HealingSprayCenter
    {
        get => Member.Entity is { } healingSprayMember ? healingSprayMember.HealingSprayCenter : _unattached.HealingSprayCenter;
        set { if (Member.Entity is { } healingSprayMember) healingSprayMember.HealingSprayCenter = value; else _unattached.HealingSprayCenter = value; }
    }
    internal int HealingSprayNextWaveTick
    {
        get => Member.Entity is { } healingSprayTickMember ? healingSprayTickMember.HealingSprayNextWaveTick : _unattached.HealingSprayNextWaveTick;
        set { if (Member.Entity is { } healingSprayTickMember) healingSprayTickMember.HealingSprayNextWaveTick = value; else _unattached.HealingSprayNextWaveTick = value; }
    }
    internal int HealingSprayCompletedWaves
    {
        get => Member.Entity is { } healingSprayWaveMember ? healingSprayWaveMember.HealingSprayCompletedWaves : _unattached.HealingSprayCompletedWaves;
        set { if (Member.Entity is { } healingSprayWaveMember) healingSprayWaveMember.HealingSprayCompletedWaves = value; else _unattached.HealingSprayCompletedWaves = value; }
    }
    internal UnitLegacy PoisonArrowsPrepaidTarget
    {
        get => Member.Entity is { } poisonPrepaidMember ? poisonPrepaidMember.PoisonArrowsPrepaidTarget : _unattached.PoisonArrowsPrepaidTarget;
        set { if (Member.Entity is { } poisonPrepaidMember) poisonPrepaidMember.PoisonArrowsPrepaidTarget = value; else _unattached.PoisonArrowsPrepaidTarget = value; }
    }
    internal bool VenomSpearSlowPoisonStacking
    {
        get => Member.Entity is { } venomStackMember ? venomStackMember.VenomSpearSlowPoisonStacking : _unattached.VenomSpearSlowPoisonStacking;
        set { if (Member.Entity is { } venomStackMember) venomStackMember.VenomSpearSlowPoisonStacking = value; else _unattached.VenomSpearSlowPoisonStacking = value; }
    }
    internal UnitLegacy IncineratePrepaidTarget
    {
        get => Member.Entity is { } incPreviewMember ? incPreviewMember.IncineratePrepaidTarget : _unattached.IncineratePrepaidTarget;
        set { if (Member.Entity is { } incPreviewMember) incPreviewMember.IncineratePrepaidTarget = value; else _unattached.IncineratePrepaidTarget = value; }
    }
    internal string HexTransformationTypeId
    {
        get => Member.Entity is { } hexMember ? hexMember.HexTransformationTypeId??"" : _unattached.HexTransformationTypeId??"";
        set { if (Member.Entity is { } hexMember) hexMember.HexTransformationTypeId = value; else _unattached.HexTransformationTypeId = value; }
    }
    internal bool OrbAttackMarker
    {
        get => Member.Entity is { } orbAttackMember ? orbAttackMember.OrbAttackMarker : _unattached.OrbAttackMarker;
        set { if (Member.Entity is { } orbAttackMember) orbAttackMember.OrbAttackMarker = value; else _unattached.OrbAttackMarker = value; }
    }
    internal ET.OpenWC3.Game.RuntimeOrbKind OrbAttackKind
    {
        get => Member.Entity is { } orbKindMember ? orbKindMember.OrbAttackKind : _unattached.OrbAttackKind;
        set { if (Member.Entity is { } orbKindMember) orbKindMember.OrbAttackKind = value; else _unattached.OrbAttackKind = value; }
    }
    internal bool AttackModOrbMarker
    {
        get => Member.Entity is { } attackModMember ? attackModMember.AttackModOrbMarker : _unattached.AttackModOrbMarker;
        set { if (Member.Entity is { } attackModMember) attackModMember.AttackModOrbMarker = value; else _unattached.AttackModOrbMarker = value; }
    }
    internal bool PhoenixEggAbilityMarker
    {
        get => Member.Entity is { } phoenixAbilityMember ? phoenixAbilityMember.PhoenixEggAbilityMarker : _unattached.PhoenixEggAbilityMarker;
        set { if (Member.Entity is { } phoenixAbilityMember) phoenixAbilityMember.PhoenixEggAbilityMarker = value; else _unattached.PhoenixEggAbilityMarker = value; }
    }
    internal bool PhoenixEggMorphPending
    {
        get => Member.Entity is { } phoenixPendingMember ? phoenixPendingMember.PhoenixEggMorphPending : _unattached.PhoenixEggMorphPending;
        set { if (Member.Entity is { } phoenixPendingMember) phoenixPendingMember.PhoenixEggMorphPending = value; else _unattached.PhoenixEggMorphPending = value; }
    }
    internal bool PhoenixEggMorphPauseApplied
    {
        get => Member.Entity is { } phoenixPauseMember ? phoenixPauseMember.PhoenixEggMorphPauseApplied : _unattached.PhoenixEggMorphPauseApplied;
        set { if (Member.Entity is { } phoenixPauseMember) phoenixPauseMember.PhoenixEggMorphPauseApplied = value; else _unattached.PhoenixEggMorphPauseApplied = value; }
    }
    internal bool PhoenixEggDismissed
    {
        get => Member.Entity is { } phoenixDismissedMember ? phoenixDismissedMember.PhoenixEggDismissed : _unattached.PhoenixEggDismissed;
        set { if (Member.Entity is { } phoenixDismissedMember) phoenixDismissedMember.PhoenixEggDismissed = value; else _unattached.PhoenixEggDismissed = value; }
    }
    internal UnitLegacy PhoenixEggSummoner
    {
        get => Member.Entity is { } phoenixSummonerMember ? phoenixSummonerMember.PhoenixEggSummoner : _unattached.PhoenixEggSummoner;
        set { if (Member.Entity is { } phoenixSummonerMember) phoenixSummonerMember.PhoenixEggSummoner = value; else _unattached.PhoenixEggSummoner = value; }
    }
    internal bool GoldMineOverlayMarker
    {
        get => Member.Entity is { } goldOverlayMarkerMember ? goldOverlayMarkerMember.GoldMineOverlayMarker : _unattached.GoldMineOverlayMarker;
        set { if (Member.Entity is { } goldOverlayMarkerMember) goldOverlayMarkerMember.GoldMineOverlayMarker = value; else _unattached.GoldMineOverlayMarker = value; }
    }
    internal int GoldMineOverlayNeutralPlayerId
    {
        get => Member.Entity is { } goldOverlayPlayerMember ? goldOverlayPlayerMember.GoldMineOverlayNeutralPlayerId : _unattached.GoldMineOverlayNeutralPlayerId;
        set { if (Member.Entity is { } goldOverlayPlayerMember) goldOverlayPlayerMember.GoldMineOverlayNeutralPlayerId = value; else _unattached.GoldMineOverlayNeutralPlayerId = value; }
    }
    internal int GoldMineOverlayNeutralTeam
    {
        get => Member.Entity is { } goldOverlayTeamMember ? goldOverlayTeamMember.GoldMineOverlayNeutralTeam : _unattached.GoldMineOverlayNeutralTeam;
        set { if (Member.Entity is { } goldOverlayTeamMember) goldOverlayTeamMember.GoldMineOverlayNeutralTeam = value; else _unattached.GoldMineOverlayNeutralTeam = value; }
    }
    internal ET.OpenWC3.War3Formats.PathingTextureMask GoldMineOverlayNeutralPathing
    {
        get => Member.Entity is { } goldOverlayPathingMember ? goldOverlayPathingMember.GoldMineOverlayNeutralPathing : _unattached.GoldMineOverlayNeutralPathing;
        set { if (Member.Entity is { } goldOverlayPathingMember) goldOverlayPathingMember.GoldMineOverlayNeutralPathing = value; else _unattached.GoldMineOverlayNeutralPathing = value; }
    }
    internal Vec2 GoldMineOverlayPosition
    {
        get => Member.Entity is { } goldOverlayPositionMember ? goldOverlayPositionMember.GoldMineOverlayPosition : _unattached.GoldMineOverlayPosition;
        set { if (Member.Entity is { } goldOverlayPositionMember) goldOverlayPositionMember.GoldMineOverlayPosition = value; else _unattached.GoldMineOverlayPosition = value; }
    }
    internal float GoldMineOverlayFacing
    {
        get => Member.Entity is { } goldOverlayFacingMember ? goldOverlayFacingMember.GoldMineOverlayFacing : _unattached.GoldMineOverlayFacing;
        set { if (Member.Entity is { } goldOverlayFacingMember) goldOverlayFacingMember.GoldMineOverlayFacing = value; else _unattached.GoldMineOverlayFacing = value; }
    }
    internal int GoldMineOverlaySnapshotResources
    {
        get => Member.Entity is { } goldOverlayResourcesMember ? goldOverlayResourcesMember.GoldMineOverlaySnapshotResources : _unattached.GoldMineOverlaySnapshotResources;
        set { if (Member.Entity is { } goldOverlayResourcesMember) goldOverlayResourcesMember.GoldMineOverlaySnapshotResources = value; else _unattached.GoldMineOverlaySnapshotResources = value; }
    }
    internal string GoldMineOverlayNeutralType
    {
        get => Member.Entity is { } goldOverlayTypeMember ? goldOverlayTypeMember.GoldMineOverlayNeutralType : _unattached.GoldMineOverlayNeutralType;
        set { if (Member.Entity is { } goldOverlayTypeMember) goldOverlayTypeMember.GoldMineOverlayNeutralType = value; else _unattached.GoldMineOverlayNeutralType = value; }
    }
    internal UnitLegacy GoldMineOverlaySource
    {
        get => Member.Entity is { } goldOverlaySourceMember ? goldOverlaySourceMember.GoldMineOverlaySource : _unattached.GoldMineOverlaySource;
        set { if (Member.Entity is { } goldOverlaySourceMember) goldOverlaySourceMember.GoldMineOverlaySource = value; else _unattached.GoldMineOverlaySource = value; }
    }
    internal World GoldMineOverlayWorld
    {
        get => Member.Entity is { } goldOverlayWorldMember ? goldOverlayWorldMember.GoldMineOverlayWorld : _unattached.GoldMineOverlayWorld;
        set { if (Member.Entity is { } goldOverlayWorldMember) goldOverlayWorldMember.GoldMineOverlayWorld = value; else _unattached.GoldMineOverlayWorld = value; }
    }
    internal UnitLegacy GoldMineOverlayOverlay
    {
        get => Member.Entity is { } goldOverlayOverlayMember ? goldOverlayOverlayMember.GoldMineOverlayOverlay : _unattached.GoldMineOverlayOverlay;
        set { if (Member.Entity is { } goldOverlayOverlayMember) goldOverlayOverlayMember.GoldMineOverlayOverlay = value; else _unattached.GoldMineOverlayOverlay = value; }
    }
    internal bool LavaSpawnSplitMarker
    {
        get => Member.Entity is { } lavaMarkerMember ? lavaMarkerMember.LavaSpawnSplitMarker : _unattached.LavaSpawnSplitMarker;
        set { if (Member.Entity is { } lavaMarkerMember) lavaMarkerMember.LavaSpawnSplitMarker = value; else _unattached.LavaSpawnSplitMarker = value; }
    }
    internal float LavaSplitDelay
    {
        get => Member.Entity is { } lavaDelayMember ? lavaDelayMember.LavaSplitDelay : _unattached.LavaSplitDelay;
        set { if (Member.Entity is { } lavaDelayMember) lavaDelayMember.LavaSplitDelay = value; else _unattached.LavaSplitDelay = value; }
    }
    internal int LavaSplitAttackCount
    {
        get => Member.Entity is { } lavaAttackMember ? lavaAttackMember.LavaSplitAttackCount : _unattached.LavaSplitAttackCount;
        set { if (Member.Entity is { } lavaAttackMember) lavaAttackMember.LavaSplitAttackCount = value; else _unattached.LavaSplitAttackCount = value; }
    }
    internal float LavaSplitHpFactor
    {
        get => Member.Entity is { } lavaHpMember ? lavaHpMember.LavaSplitHpFactor : _unattached.LavaSplitHpFactor;
        set { if (Member.Entity is { } lavaHpMember) lavaHpMember.LavaSplitHpFactor = value; else _unattached.LavaSplitHpFactor = value; }
    }
    internal float LavaSplitDurationBonus
    {
        get => Member.Entity is { } lavaDurationMember ? lavaDurationMember.LavaSplitDurationBonus : _unattached.LavaSplitDurationBonus;
        set { if (Member.Entity is { } lavaDurationMember) lavaDurationMember.LavaSplitDurationBonus = value; else _unattached.LavaSplitDurationBonus = value; }
    }
    internal int LavaSplitGenerations
    {
        get => Member.Entity is { } lavaGenerationsMember ? lavaGenerationsMember.LavaSplitGenerations : _unattached.LavaSplitGenerations;
        set { if (Member.Entity is { } lavaGenerationsMember) lavaGenerationsMember.LavaSplitGenerations = value; else _unattached.LavaSplitGenerations = value; }
    }
    internal float LavaSplitDistance
    {
        get => Member.Entity is { } lavaDistanceMember ? lavaDistanceMember.LavaSplitDistance : _unattached.LavaSplitDistance;
        set { if (Member.Entity is { } lavaDistanceMember) lavaDistanceMember.LavaSplitDistance = value; else _unattached.LavaSplitDistance = value; }
    }
    internal ET.OpenWC3.Game.RuntimeLavaMissileSettings LavaSplitMissile
    {
        get => Member.Entity is { } lavaMissileMember ? lavaMissileMember.LavaSplitMissile : _unattached.LavaSplitMissile;
        set { if (Member.Entity is { } lavaMissileMember) lavaMissileMember.LavaSplitMissile = value; else _unattached.LavaSplitMissile = value; }
    }
    internal TargetFlags LavaSplitTargets
    {
        get => Member.Entity is { } lavaTargetsMember ? lavaTargetsMember.LavaSplitTargets : _unattached.LavaSplitTargets;
        set { if (Member.Entity is { } lavaTargetsMember) lavaTargetsMember.LavaSplitTargets = value; else _unattached.LavaSplitTargets = value; }
    }
    internal int LavaSplitInitialGenerations
    {
        get => Member.Entity is { } lavaInitialMember ? lavaInitialMember.LavaSplitInitialGenerations : _unattached.LavaSplitInitialGenerations;
        set { if (Member.Entity is { } lavaInitialMember) lavaInitialMember.LavaSplitInitialGenerations = value; else _unattached.LavaSplitInitialGenerations = value; }
    }
    internal bool CoupleAbilityMarker
    {
        get => Member.Entity is { } coupleMember ? coupleMember.CoupleAbilityMarker : _unattached.CoupleAbilityMarker;
        set { if (Member.Entity is { } coupleMember) coupleMember.CoupleAbilityMarker = value; else _unattached.CoupleAbilityMarker = value; }
    }
    internal bool CargoHoldAbilityMarker
    {
        get => Member.Entity is { } cargoHoldMember ? cargoHoldMember.CargoHoldAbilityMarker : _unattached.CargoHoldAbilityMarker;
        set { if (Member.Entity is { } cargoHoldMember) cargoHoldMember.CargoHoldAbilityMarker = value; else _unattached.CargoHoldAbilityMarker = value; }
    }
    internal bool CargoLoadAbilityMarker
    {
        get => Member.Entity is { } cargoLoadMember ? cargoLoadMember.CargoLoadAbilityMarker : _unattached.CargoLoadAbilityMarker;
        set { if (Member.Entity is { } cargoLoadMember) cargoLoadMember.CargoLoadAbilityMarker = value; else _unattached.CargoLoadAbilityMarker = value; }
    }
    internal bool CargoDropAbilityMarker
    {
        get => Member.Entity is { } cargoDropMember ? cargoDropMember.CargoDropAbilityMarker : _unattached.CargoDropAbilityMarker;
        set { if (Member.Entity is { } cargoDropMember) cargoDropMember.CargoDropAbilityMarker = value; else _unattached.CargoDropAbilityMarker = value; }
    }
    internal bool CargoDropInstant
    {
        get => Member.Entity is { } cargoInstantMember ? cargoInstantMember.CargoDropInstant : _unattached.CargoDropInstant;
        set { if (Member.Entity is { } cargoInstantMember) cargoInstantMember.CargoDropInstant = value; else _unattached.CargoDropInstant = value; }
    }
    internal bool MeatCargoAbilityMarker
    {
        get => Member.Entity is { } meatCargoMember ? meatCargoMember.MeatCargoAbilityMarker : _unattached.MeatCargoAbilityMarker;
        set { if (Member.Entity is { } meatCargoMember) meatCargoMember.MeatCargoAbilityMarker = value; else _unattached.MeatCargoAbilityMarker = value; }
    }
    internal bool MeatLoadAbilityMarker
    {
        get => Member.Entity is { } meatLoadMember ? meatLoadMember.MeatLoadAbilityMarker : _unattached.MeatLoadAbilityMarker;
        set { if (Member.Entity is { } meatLoadMember) meatLoadMember.MeatLoadAbilityMarker = value; else _unattached.MeatLoadAbilityMarker = value; }
    }
    internal bool MeatDropAbilityMarker
    {
        get => Member.Entity is { } meatDropMember ? meatDropMember.MeatDropAbilityMarker : _unattached.MeatDropAbilityMarker;
        set { if (Member.Entity is { } meatDropMember) meatDropMember.MeatDropAbilityMarker = value; else _unattached.MeatDropAbilityMarker = value; }
    }
    internal List<(UnitLegacy unit,bool hidden)> MeatCargoCorpseEntries
    {
        get
        {
            if (Member.Entity is { } meatCorpseMember) return meatCorpseMember.MeatCargoCorpseEntries ??= new();
            return _unattached.MeatCargoCorpseEntries ??= new();
        }
    }
    internal bool SpellBookAbilityMarker
    {
        get => Member.Entity is { } spellBookMember ? spellBookMember.SpellBookAbilityMarker : _unattached.SpellBookAbilityMarker;
        set { if (Member.Entity is { } spellBookMember) spellBookMember.SpellBookAbilityMarker = value; else _unattached.SpellBookAbilityMarker = value; }
    }
    internal List<Ability> SpellBookCreatedChildren
    {
        get
        {
            if (Member.Entity is { } spellBookChildrenMember) return spellBookChildrenMember.SpellBookCreatedChildren ??= new();
            return _unattached.SpellBookCreatedChildren ??= new();
        }
    }
    internal bool LocustSwarmAbilityMarker
    {
        get => Member.Entity is { } locustSwarmAbilityMarkerMember ? locustSwarmAbilityMarkerMember.LocustSwarmAbilityMarker : _unattached.LocustSwarmAbilityMarker;
        set { if (Member.Entity is { } locustSwarmAbilityMarkerMember) locustSwarmAbilityMarkerMember.LocustSwarmAbilityMarker = value; else _unattached.LocustSwarmAbilityMarker = value; }
    }
    internal bool LocustSwarmAgentMarker
    {
        get => Member.Entity is { } locustSwarmAgentMarkerMember ? locustSwarmAgentMarkerMember.LocustSwarmAgentMarker : _unattached.LocustSwarmAgentMarker;
        set { if (Member.Entity is { } locustSwarmAgentMarkerMember) locustSwarmAgentMarkerMember.LocustSwarmAgentMarker = value; else _unattached.LocustSwarmAgentMarker = value; }
    }
    internal ObjectDataAbility LocustSwarmAgentSource
    {
        get => Member.Entity is { } locustSwarmAgentSourceMember ? locustSwarmAgentSourceMember.LocustSwarmAgentSource : _unattached.LocustSwarmAgentSource;
        set { if (Member.Entity is { } locustSwarmAgentSourceMember) locustSwarmAgentSourceMember.LocustSwarmAgentSource = value; else _unattached.LocustSwarmAgentSource = value; }
    }
    internal UnitLegacy LocustSwarmAgentCaster
    {
        get => Member.Entity is { } locustSwarmAgentCasterMember ? locustSwarmAgentCasterMember.LocustSwarmAgentCaster : _unattached.LocustSwarmAgentCaster;
        set { if (Member.Entity is { } locustSwarmAgentCasterMember) locustSwarmAgentCasterMember.LocustSwarmAgentCaster = value; else _unattached.LocustSwarmAgentCaster = value; }
    }
    internal float LocustSwarmAgentFactor
    {
        get => Member.Entity is { } locustSwarmAgentFactorMember ? locustSwarmAgentFactorMember.LocustSwarmAgentFactor : _unattached.LocustSwarmAgentFactor;
        set { if (Member.Entity is { } locustSwarmAgentFactorMember) locustSwarmAgentFactorMember.LocustSwarmAgentFactor = value; else _unattached.LocustSwarmAgentFactor = value; }
    }
    internal float LocustSwarmAgentThreshold
    {
        get => Member.Entity is { } locustSwarmAgentThresholdMember ? locustSwarmAgentThresholdMember.LocustSwarmAgentThreshold : _unattached.LocustSwarmAgentThreshold;
        set { if (Member.Entity is { } locustSwarmAgentThresholdMember) locustSwarmAgentThresholdMember.LocustSwarmAgentThreshold = value; else _unattached.LocustSwarmAgentThreshold = value; }
    }
    internal float LocustSwarmAgentArea
    {
        get => Member.Entity is { } locustSwarmAgentAreaMember ? locustSwarmAgentAreaMember.LocustSwarmAgentArea : _unattached.LocustSwarmAgentArea;
        set { if (Member.Entity is { } locustSwarmAgentAreaMember) locustSwarmAgentAreaMember.LocustSwarmAgentArea = value; else _unattached.LocustSwarmAgentArea = value; }
    }
    internal int LocustSwarmAgentMaximumUnitsPerTarget
    {
        get => Member.Entity is { } locustSwarmAgentMaximumUnitsPerTargetMember ? locustSwarmAgentMaximumUnitsPerTargetMember.LocustSwarmAgentMaximumUnitsPerTarget : _unattached.LocustSwarmAgentMaximumUnitsPerTarget;
        set { if (Member.Entity is { } locustSwarmAgentMaximumUnitsPerTargetMember) locustSwarmAgentMaximumUnitsPerTargetMember.LocustSwarmAgentMaximumUnitsPerTarget = value; else _unattached.LocustSwarmAgentMaximumUnitsPerTarget = value; }
    }
    internal bool StormBoltAbilityMarker
    {
        get => Member.Entity is { } stormBoltMember ? stormBoltMember.StormBoltAbilityMarker : _unattached.StormBoltAbilityMarker;
        set { if (Member.Entity is { } stormBoltMember) stormBoltMember.StormBoltAbilityMarker = value; else _unattached.StormBoltAbilityMarker = value; }
    }
    internal bool BlizzardAbilityMarker
    {
        get => Member.Entity is { } blizzardMember ? blizzardMember.BlizzardAbilityMarker : _unattached.BlizzardAbilityMarker;
        set { if (Member.Entity is { } blizzardMember) blizzardMember.BlizzardAbilityMarker = value; else _unattached.BlizzardAbilityMarker = value; }
    }
    internal bool ChannelAbilityMarker
    {
        get => Member.Entity is { } channelMember ? channelMember.ChannelAbilityMarker : _unattached.ChannelAbilityMarker;
        set { if (Member.Entity is { } channelMember) channelMember.ChannelAbilityMarker = value; else _unattached.ChannelAbilityMarker = value; }
    }
    internal bool AlternateFormAbilityMarker
    {
        get => Member.Entity is { } alternateFormAbilityMarkerMember ? alternateFormAbilityMarkerMember.AlternateFormAbilityMarker : _unattached.AlternateFormAbilityMarker;
        set { if (Member.Entity is { } alternateFormAbilityMarkerMember) alternateFormAbilityMarkerMember.AlternateFormAbilityMarker = value; else _unattached.AlternateFormAbilityMarker = value; }
    }
    internal bool RoboGoblinAbilityMarker
    {
        get => Member.Entity is { } roboGoblinAbilityMarkerMember ? roboGoblinAbilityMarkerMember.RoboGoblinAbilityMarker : _unattached.RoboGoblinAbilityMarker;
        set { if (Member.Entity is { } roboGoblinAbilityMarkerMember) roboGoblinAbilityMarkerMember.RoboGoblinAbilityMarker = value; else _unattached.RoboGoblinAbilityMarker = value; }
    }
    internal string AlternateFormBaseCode
    {
        get => Member.Entity is { } alternateFormBaseCodeMember ? alternateFormBaseCodeMember.AlternateFormBaseCode : _unattached.AlternateFormBaseCode;
        set { if (Member.Entity is { } alternateFormBaseCodeMember) alternateFormBaseCodeMember.AlternateFormBaseCode = value; else _unattached.AlternateFormBaseCode = value; }
    }
    internal double AlternateFormReverseScanRemaining
    {
        get => Member.Entity is { } alternateFormReverseScanRemainingMember ? alternateFormReverseScanRemainingMember.AlternateFormReverseScanRemaining : _unattached.AlternateFormReverseScanRemaining;
        set { if (Member.Entity is { } alternateFormReverseScanRemainingMember) alternateFormReverseScanRemainingMember.AlternateFormReverseScanRemaining = value; else _unattached.AlternateFormReverseScanRemaining = value; }
    }
    internal float AlternateFormUndeadScanRemaining
    {
        get => Member.Entity is { } alternateFormUndeadScanRemainingMember ? alternateFormUndeadScanRemainingMember.AlternateFormUndeadScanRemaining : _unattached.AlternateFormUndeadScanRemaining;
        set { if (Member.Entity is { } alternateFormUndeadScanRemainingMember) alternateFormUndeadScanRemainingMember.AlternateFormUndeadScanRemaining = value; else _unattached.AlternateFormUndeadScanRemaining = value; }
    }
    internal float AlternateFormStoneRegen
    {
        get => Member.Entity is { } alternateFormStoneRegenMember ? alternateFormStoneRegenMember.AlternateFormStoneRegen : _unattached.AlternateFormStoneRegen;
        set { if (Member.Entity is { } alternateFormStoneRegenMember) alternateFormStoneRegenMember.AlternateFormStoneRegen = value; else _unattached.AlternateFormStoneRegen = value; }
    }
    internal float AlternateFormCorporealScanRemaining
    {
        get => Member.Entity is { } alternateFormCorporealScanRemainingMember ? alternateFormCorporealScanRemainingMember.AlternateFormCorporealScanRemaining : _unattached.AlternateFormCorporealScanRemaining;
        set { if (Member.Entity is { } alternateFormCorporealScanRemainingMember) alternateFormCorporealScanRemainingMember.AlternateFormCorporealScanRemaining = value; else _unattached.AlternateFormCorporealScanRemaining = value; }
    }
    internal bool AlternateFormBurrowInvisible
    {
        get => Member.Entity is { } alternateFormBurrowInvisibleMember ? alternateFormBurrowInvisibleMember.AlternateFormBurrowInvisible : _unattached.AlternateFormBurrowInvisible;
        set { if (Member.Entity is { } alternateFormBurrowInvisibleMember) alternateFormBurrowInvisibleMember.AlternateFormBurrowInvisible = value; else _unattached.AlternateFormBurrowInvisible = value; }
    }
    internal bool AlternateFormStoneImmune
    {
        get => Member.Entity is { } alternateFormStoneImmuneMember ? alternateFormStoneImmuneMember.AlternateFormStoneImmune : _unattached.AlternateFormStoneImmune;
        set { if (Member.Entity is { } alternateFormStoneImmuneMember) alternateFormStoneImmuneMember.AlternateFormStoneImmune = value; else _unattached.AlternateFormStoneImmune = value; }
    }
    internal bool AlternateFormRestSnared
    {
        get => Member.Entity is { } alternateFormRestSnaredMember ? alternateFormRestSnaredMember.AlternateFormRestSnared : _unattached.AlternateFormRestSnared;
        set { if (Member.Entity is { } alternateFormRestSnaredMember) alternateFormRestSnaredMember.AlternateFormRestSnared = value; else _unattached.AlternateFormRestSnared = value; }
    }
    internal bool AlternateFormCorporealEthereal
    {
        get => Member.Entity is { } alternateFormCorporealEtherealMember ? alternateFormCorporealEtherealMember.AlternateFormCorporealEthereal : _unattached.AlternateFormCorporealEthereal;
        set { if (Member.Entity is { } alternateFormCorporealEtherealMember) alternateFormCorporealEtherealMember.AlternateFormCorporealEthereal = value; else _unattached.AlternateFormCorporealEthereal = value; }
    }
    internal ObjectDataAbility RoboGoblinHero
    {
        get => Member.Entity is { } roboGoblinHeroMember ? roboGoblinHeroMember.RoboGoblinHero : _unattached.RoboGoblinHero;
        set { if (Member.Entity is { } roboGoblinHeroMember) roboGoblinHeroMember.RoboGoblinHero = value; else _unattached.RoboGoblinHero = value; }
    }
    internal int RoboGoblinStrengthValue
    {
        get => Member.Entity is { } roboGoblinStrengthValueMember ? roboGoblinStrengthValueMember.RoboGoblinStrengthValue : _unattached.RoboGoblinStrengthValue;
        set { if (Member.Entity is { } roboGoblinStrengthValueMember) roboGoblinStrengthValueMember.RoboGoblinStrengthValue = value; else _unattached.RoboGoblinStrengthValue = value; }
    }
    internal float RoboGoblinArmorValue
    {
        get => Member.Entity is { } roboGoblinArmorValueMember ? roboGoblinArmorValueMember.RoboGoblinArmorValue : _unattached.RoboGoblinArmorValue;
        set { if (Member.Entity is { } roboGoblinArmorValueMember) roboGoblinArmorValueMember.RoboGoblinArmorValue = value; else _unattached.RoboGoblinArmorValue = value; }
    }
    internal bool FanOfKnivesAbilityMarker
    {
        get => Member.Entity is { } fanOfKnivesMember ? fanOfKnivesMember.FanOfKnivesAbilityMarker : _unattached.FanOfKnivesAbilityMarker;
        set { if (Member.Entity is { } fanOfKnivesMember) fanOfKnivesMember.FanOfKnivesAbilityMarker = value; else _unattached.FanOfKnivesAbilityMarker = value; }
    }
    internal bool SummonAbilityMarker
    {
        get => Member.Entity is { } summonMember ? summonMember.SummonAbilityMarker : _unattached.SummonAbilityMarker;
        set { if (Member.Entity is { } summonMember) summonMember.SummonAbilityMarker = value; else _unattached.SummonAbilityMarker = value; }
    }
    internal string SummonBaseCode
    {
        get => Member.Entity is { } summonCodeMember ? summonCodeMember.SummonBaseCode??"" : _unattached.SummonBaseCode??"";
        set { if (Member.Entity is { } summonCodeMember) summonCodeMember.SummonBaseCode = value; else _unattached.SummonBaseCode = value; }
    }
    internal List<UnitLegacy> SummonActiveSummons
    {
        get
        {
            if (Member.Entity is { } summonListMember) return summonListMember.SummonActiveSummons ??= new();
            return _unattached.SummonActiveSummons ??= new();
        }
    }
    internal bool MilitiaAbilityMarker
    {
        get => Member.Entity is { } militiaAbilityMarkerMember ? militiaAbilityMarkerMember.MilitiaAbilityMarker : _unattached.MilitiaAbilityMarker;
        set { if (Member.Entity is { } militiaAbilityMarkerMember) militiaAbilityMarkerMember.MilitiaAbilityMarker = value; else _unattached.MilitiaAbilityMarker = value; }
    }
    internal bool CallToArmsAbilityMarker
    {
        get => Member.Entity is { } callToArmsAbilityMarkerMember ? callToArmsAbilityMarkerMember.CallToArmsAbilityMarker : _unattached.CallToArmsAbilityMarker;
        set { if (Member.Entity is { } callToArmsAbilityMarkerMember) callToArmsAbilityMarkerMember.CallToArmsAbilityMarker = value; else _unattached.CallToArmsAbilityMarker = value; }
    }
    internal bool CallToArmsActive
    {
        get => Member.Entity is { } callToArmsActiveMember ? callToArmsActiveMember.CallToArmsActive : _unattached.CallToArmsActive;
        set { if (Member.Entity is { } callToArmsActiveMember) callToArmsActiveMember.CallToArmsActive = value; else _unattached.CallToArmsActive = value; }
    }
    internal bool RootAbilityMarker
    {
        get => Member.Entity is { } rootAbilityMarkerMember ? rootAbilityMarkerMember.RootAbilityMarker : _unattached.RootAbilityMarker;
        set { if (Member.Entity is { } rootAbilityMarkerMember) rootAbilityMarkerMember.RootAbilityMarker = value; else _unattached.RootAbilityMarker = value; }
    }
    internal bool RootTransitioning
    {
        get => Member.Entity is { } rootTransitioningMember ? rootTransitioningMember.RootTransitioning : _unattached.RootTransitioning;
        set { if (Member.Entity is { } rootTransitioningMember) rootTransitioningMember.RootTransitioning = value; else _unattached.RootTransitioning = value; }
    }
    internal bool MonsoonAbilityMarker
    {
        get => Member.Entity is { } monsoonAbilityMarkerMember ? monsoonAbilityMarkerMember.MonsoonAbilityMarker : _unattached.MonsoonAbilityMarker;
        set { if (Member.Entity is { } monsoonAbilityMarkerMember) monsoonAbilityMarkerMember.MonsoonAbilityMarker = value; else _unattached.MonsoonAbilityMarker = value; }
    }
    internal bool MonsoonDrainAbilityMarker
    {
        get => Member.Entity is { } monsoonDrainAbilityMarkerMember ? monsoonDrainAbilityMarkerMember.MonsoonDrainAbilityMarker : _unattached.MonsoonDrainAbilityMarker;
        set { if (Member.Entity is { } monsoonDrainAbilityMarkerMember) monsoonDrainAbilityMarkerMember.MonsoonDrainAbilityMarker = value; else _unattached.MonsoonDrainAbilityMarker = value; }
    }
    internal bool StarfallDrainAbilityMarker
    {
        get => Member.Entity is { } starfallDrainAbilityMarkerMember ? starfallDrainAbilityMarkerMember.StarfallDrainAbilityMarker : _unattached.StarfallDrainAbilityMarker;
        set { if (Member.Entity is { } starfallDrainAbilityMarkerMember) starfallDrainAbilityMarkerMember.StarfallDrainAbilityMarker = value; else _unattached.StarfallDrainAbilityMarker = value; }
    }
    internal Vec2 MonsoonPoint
    {
        get => Member.Entity is { } monsoonPointMember ? monsoonPointMember.MonsoonPoint : _unattached.MonsoonPoint;
        set { if (Member.Entity is { } monsoonPointMember) monsoonPointMember.MonsoonPoint = value; else _unattached.MonsoonPoint = value; }
    }
    internal float MonsoonRemaining
    {
        get => Member.Entity is { } monsoonRemainingMember ? monsoonRemainingMember.MonsoonRemaining : _unattached.MonsoonRemaining;
        set { if (Member.Entity is { } monsoonRemainingMember) monsoonRemainingMember.MonsoonRemaining = value; else _unattached.MonsoonRemaining = value; }
    }
    internal EntityRef<War3SpecialEffect> MonsoonRain
    {
        get => Member.Entity is { } monsoonRainMember ? monsoonRainMember.MonsoonRain : _unattached.MonsoonRain;
        set { if (Member.Entity is { } monsoonRainMember) monsoonRainMember.MonsoonRain = value; else _unattached.MonsoonRain = value; }
    }
    internal int MonsoonNextReactionTick
    {
        get => Member.Entity is { } monsoonNextReactionTickMember ? monsoonNextReactionTickMember.MonsoonNextReactionTick : _unattached.MonsoonNextReactionTick;
        set { if (Member.Entity is { } monsoonNextReactionTickMember) monsoonNextReactionTickMember.MonsoonNextReactionTick = value; else _unattached.MonsoonNextReactionTick = value; }
    }
    internal Dictionary<UnitLegacy,ObjectDataAbility> MonsoonRecipients
    {
        get
        {
            if (Member.Entity is { } monsoonRecipientsMember) return monsoonRecipientsMember.MonsoonRecipients ??= new();
            return _unattached.MonsoonRecipients ??= new();
        }
    }
    internal HashSet<UnitLegacy> MonsoonSeen
    {
        get
        {
            if (Member.Entity is { } monsoonSeenMember) return monsoonSeenMember.MonsoonSeen ??= new();
            return _unattached.MonsoonSeen ??= new();
        }
    }
    internal ET.OpenWC3.Game.War3TypeData MonsoonData
    {
        get => Member.Entity is { } monsoonDataMember ? monsoonDataMember.MonsoonData : _unattached.MonsoonData;
        set { if (Member.Entity is { } monsoonDataMember) monsoonDataMember.MonsoonData = value; else _unattached.MonsoonData = value; }
    }
    internal float MonsoonRadius
    {
        get => Member.Entity is { } monsoonRadiusMember ? monsoonRadiusMember.MonsoonRadius : _unattached.MonsoonRadius;
        set { if (Member.Entity is { } monsoonRadiusMember) monsoonRadiusMember.MonsoonRadius = value; else _unattached.MonsoonRadius = value; }
    }
    internal IReadOnlyList<string> MonsoonLightningEffects
    {
        get => Member.Entity is { } monsoonLightningEffectsMember ? monsoonLightningEffectsMember.MonsoonLightningEffects : _unattached.MonsoonLightningEffects;
        set { if (Member.Entity is { } monsoonLightningEffectsMember) monsoonLightningEffectsMember.MonsoonLightningEffects = value; else _unattached.MonsoonLightningEffects = value; }
    }
    internal ObjectDataAbility MonsoonDrainMonsoon
    {
        get => Member.Entity is { } monsoonDrainMonsoonMember ? monsoonDrainMonsoonMember.MonsoonDrainMonsoon : _unattached.MonsoonDrainMonsoon;
        set { if (Member.Entity is { } monsoonDrainMonsoonMember) monsoonDrainMonsoonMember.MonsoonDrainMonsoon = value; else _unattached.MonsoonDrainMonsoon = value; }
    }
    internal UnitLegacy MonsoonDrainSource
    {
        get => Member.Entity is { } monsoonDrainSourceMember ? monsoonDrainSourceMember.MonsoonDrainSource : _unattached.MonsoonDrainSource;
        set { if (Member.Entity is { } monsoonDrainSourceMember) monsoonDrainSourceMember.MonsoonDrainSource = value; else _unattached.MonsoonDrainSource = value; }
    }
    internal float MonsoonDrainDamage
    {
        get => Member.Entity is { } monsoonDrainDamageMember ? monsoonDrainDamageMember.MonsoonDrainDamage : _unattached.MonsoonDrainDamage;
        set { if (Member.Entity is { } monsoonDrainDamageMember) monsoonDrainDamageMember.MonsoonDrainDamage = value; else _unattached.MonsoonDrainDamage = value; }
    }
    internal float MonsoonDrainInitial
    {
        get => Member.Entity is { } monsoonDrainInitialMember ? monsoonDrainInitialMember.MonsoonDrainInitial : _unattached.MonsoonDrainInitial;
        set { if (Member.Entity is { } monsoonDrainInitialMember) monsoonDrainInitialMember.MonsoonDrainInitial = value; else _unattached.MonsoonDrainInitial = value; }
    }
    internal bool EvasionAbilityMarker
    {
        get => Member.Entity is { } evasionAbilityMarkerMember ? evasionAbilityMarkerMember.EvasionAbilityMarker : _unattached.EvasionAbilityMarker;
        set { if (Member.Entity is { } evasionAbilityMarkerMember) evasionAbilityMarkerMember.EvasionAbilityMarker = value; else _unattached.EvasionAbilityMarker = value; }
    }
    internal bool VampiricOrbAbilityMarker
    {
        get => Member.Entity is { } vampiricOrbAbilityMarkerMember ? vampiricOrbAbilityMarkerMember.VampiricOrbAbilityMarker : _unattached.VampiricOrbAbilityMarker;
        set { if (Member.Entity is { } vampiricOrbAbilityMarkerMember) vampiricOrbAbilityMarkerMember.VampiricOrbAbilityMarker = value; else _unattached.VampiricOrbAbilityMarker = value; }
    }
    internal float VampiricOrbAmount
    {
        get => Member.Entity is { } vampiricOrbAmountMember ? vampiricOrbAmountMember.VampiricOrbAmount : _unattached.VampiricOrbAmount;
        set { if (Member.Entity is { } vampiricOrbAmountMember) vampiricOrbAmountMember.VampiricOrbAmount = value; else _unattached.VampiricOrbAmount = value; }
    }
    internal bool BlinkAbilityMarker
    {
        get => Member.Entity is { } blinkMember ? blinkMember.BlinkAbilityMarker : _unattached.BlinkAbilityMarker;
        set { if (Member.Entity is { } blinkMember) blinkMember.BlinkAbilityMarker = value; else _unattached.BlinkAbilityMarker = value; }
    }
    internal bool BerserkAbilityMarker
    {
        get => Member.Entity is { } berserkMember ? berserkMember.BerserkAbilityMarker : _unattached.BerserkAbilityMarker;
        set { if (Member.Entity is { } berserkMember) berserkMember.BerserkAbilityMarker = value; else _unattached.BerserkAbilityMarker = value; }
    }
    internal bool CharmAbilityMarker
    {
        get => Member.Entity is { } charmAbilityMarkerMember ? charmAbilityMarkerMember.CharmAbilityMarker : _unattached.CharmAbilityMarker;
        set { if (Member.Entity is { } charmAbilityMarkerMember) charmAbilityMarkerMember.CharmAbilityMarker = value; else _unattached.CharmAbilityMarker = value; }
    }
    internal int CharmMaximumCreepLevel
    {
        get => Member.Entity is { } charmMaximumCreepLevelMember ? charmMaximumCreepLevelMember.CharmMaximumCreepLevel : _unattached.CharmMaximumCreepLevel;
        set { if (Member.Entity is { } charmMaximumCreepLevelMember) charmMaximumCreepLevelMember.CharmMaximumCreepLevel = value; else _unattached.CharmMaximumCreepLevel = value; }
    }
    internal bool HolyLightAbilityMarker
    {
        get => Member.Entity is { } holyLightAbilityMarkerMember ? holyLightAbilityMarkerMember.HolyLightAbilityMarker : _unattached.HolyLightAbilityMarker;
        set { if (Member.Entity is { } holyLightAbilityMarkerMember) holyLightAbilityMarkerMember.HolyLightAbilityMarker = value; else _unattached.HolyLightAbilityMarker = value; }
    }
    internal float HolyLightHealAmount
    {
        get => Member.Entity is { } holyLightHealAmountMember ? holyLightHealAmountMember.HolyLightHealAmount : _unattached.HolyLightHealAmount;
        set { if (Member.Entity is { } holyLightHealAmountMember) holyLightHealAmountMember.HolyLightHealAmount = value; else _unattached.HolyLightHealAmount = value; }
    }
    internal bool ChainLightningAbilityMarker
    {
        get => Member.Entity is { } chainLightningAbilityMarkerMember ? chainLightningAbilityMarkerMember.ChainLightningAbilityMarker : _unattached.ChainLightningAbilityMarker;
        set { if (Member.Entity is { } chainLightningAbilityMarkerMember) chainLightningAbilityMarkerMember.ChainLightningAbilityMarker = value; else _unattached.ChainLightningAbilityMarker = value; }
    }
    internal float ChainLightningDamage
    {
        get => Member.Entity is { } chainLightningDamageMember ? chainLightningDamageMember.ChainLightningDamage : _unattached.ChainLightningDamage;
        set { if (Member.Entity is { } chainLightningDamageMember) chainLightningDamageMember.ChainLightningDamage = value; else _unattached.ChainLightningDamage = value; }
    }
    internal int ChainLightningTargetCount
    {
        get => Member.Entity is { } chainLightningTargetCountMember ? chainLightningTargetCountMember.ChainLightningTargetCount : _unattached.ChainLightningTargetCount;
        set { if (Member.Entity is { } chainLightningTargetCountMember) chainLightningTargetCountMember.ChainLightningTargetCount = value; else _unattached.ChainLightningTargetCount = value; }
    }
    internal float ChainLightningDamageReduction
    {
        get => Member.Entity is { } chainLightningDamageReductionMember ? chainLightningDamageReductionMember.ChainLightningDamageReduction : _unattached.ChainLightningDamageReduction;
        set { if (Member.Entity is { } chainLightningDamageReductionMember) chainLightningDamageReductionMember.ChainLightningDamageReduction = value; else _unattached.ChainLightningDamageReduction = value; }
    }
    internal float ChainLightningJumpRange
    {
        get => Member.Entity is { } chainLightningJumpRangeMember ? chainLightningJumpRangeMember.ChainLightningJumpRange : _unattached.ChainLightningJumpRange;
        set { if (Member.Entity is { } chainLightningJumpRangeMember) chainLightningJumpRangeMember.ChainLightningJumpRange = value; else _unattached.ChainLightningJumpRange = value; }
    }
    internal bool CriticalStrikeAbilityMarker
    {
        get => Member.Entity is { } criticalStrikeMember ? criticalStrikeMember.CriticalStrikeAbilityMarker : _unattached.CriticalStrikeAbilityMarker;
        set { if (Member.Entity is { } criticalStrikeMember) criticalStrikeMember.CriticalStrikeAbilityMarker = value; else _unattached.CriticalStrikeAbilityMarker = value; }
    }
    internal bool SilenceAbilityMarker
    {
        get => Member.Entity is { } silenceAbilityMarkerMember ? silenceAbilityMarkerMember.SilenceAbilityMarker : _unattached.SilenceAbilityMarker;
        set { if (Member.Entity is { } silenceAbilityMarkerMember) silenceAbilityMarkerMember.SilenceAbilityMarker = value; else _unattached.SilenceAbilityMarker = value; }
    }
    internal float SilenceAreaOfEffect
    {
        get => Member.Entity is { } silenceAreaOfEffectMember ? silenceAreaOfEffectMember.SilenceAreaOfEffect : _unattached.SilenceAreaOfEffect;
        set { if (Member.Entity is { } silenceAreaOfEffectMember) silenceAreaOfEffectMember.SilenceAreaOfEffect = value; else _unattached.SilenceAreaOfEffect = value; }
    }
    internal float SilenceDurationValue
    {
        get => Member.Entity is { } silenceDurationValueMember ? silenceDurationValueMember.SilenceDurationValue : _unattached.SilenceDurationValue;
        set { if (Member.Entity is { } silenceDurationValueMember) silenceDurationValueMember.SilenceDurationValue = value; else _unattached.SilenceDurationValue = value; }
    }
    internal bool BloodlustAbilityMarker
    {
        get => Member.Entity is { } bloodlustMember ? bloodlustMember.BloodlustAbilityMarker : _unattached.BloodlustAbilityMarker;
        set { if (Member.Entity is { } bloodlustMember) bloodlustMember.BloodlustAbilityMarker = value; else _unattached.BloodlustAbilityMarker = value; }
    }
    internal bool WhirlWindAbilityMarker
    {
        get => Member.Entity is { } whirlWindAbilityMarkerMember ? whirlWindAbilityMarkerMember.WhirlWindAbilityMarker : _unattached.WhirlWindAbilityMarker;
        set { if (Member.Entity is { } whirlWindAbilityMarkerMember) whirlWindAbilityMarkerMember.WhirlWindAbilityMarker = value; else _unattached.WhirlWindAbilityMarker = value; }
    }
    internal float WhirlWindDamagePerSecond
    {
        get => Member.Entity is { } whirlWindDamagePerSecondMember ? whirlWindDamagePerSecondMember.WhirlWindDamagePerSecond : _unattached.WhirlWindDamagePerSecond;
        set { if (Member.Entity is { } whirlWindDamagePerSecondMember) whirlWindDamagePerSecondMember.WhirlWindDamagePerSecond = value; else _unattached.WhirlWindDamagePerSecond = value; }
    }
    internal float WhirlWindAreaOfEffect
    {
        get => Member.Entity is { } whirlWindAreaOfEffectMember ? whirlWindAreaOfEffectMember.WhirlWindAreaOfEffect : _unattached.WhirlWindAreaOfEffect;
        set { if (Member.Entity is { } whirlWindAreaOfEffectMember) whirlWindAreaOfEffectMember.WhirlWindAreaOfEffect = value; else _unattached.WhirlWindAreaOfEffect = value; }
    }
    internal float WhirlWindBuffDuration
    {
        get => Member.Entity is { } whirlWindBuffDurationMember ? whirlWindBuffDurationMember.WhirlWindBuffDuration : _unattached.WhirlWindBuffDuration;
        set { if (Member.Entity is { } whirlWindBuffDurationMember) whirlWindBuffDurationMember.WhirlWindBuffDuration = value; else _unattached.WhirlWindBuffDuration = value; }
    }
    internal bool ImmolationAbilityMarker
    {
        get => Member.Entity is { } immolationAbilityMarkerMember ? immolationAbilityMarkerMember.ImmolationAbilityMarker : _unattached.ImmolationAbilityMarker;
        set { if (Member.Entity is { } immolationAbilityMarkerMember) immolationAbilityMarkerMember.ImmolationAbilityMarker = value; else _unattached.ImmolationAbilityMarker = value; }
    }
    internal bool ImmolationActive
    {
        get => Member.Entity is { } immolationActiveMember ? immolationActiveMember.ImmolationActive : _unattached.ImmolationActive;
        set { if (Member.Entity is { } immolationActiveMember) immolationActiveMember.ImmolationActive = value; else _unattached.ImmolationActive = value; }
    }
    internal float ImmolationTickAcc
    {
        get => Member.Entity is { } immolationTickAccMember ? immolationTickAccMember.ImmolationTickAcc : _unattached.ImmolationTickAcc;
        set { if (Member.Entity is { } immolationTickAccMember) immolationTickAccMember.ImmolationTickAcc = value; else _unattached.ImmolationTickAcc = value; }
    }
    internal float ImmolationManaAcc
    {
        get => Member.Entity is { } immolationManaAccMember ? immolationManaAccMember.ImmolationManaAcc : _unattached.ImmolationManaAcc;
        set { if (Member.Entity is { } immolationManaAccMember) immolationManaAccMember.ImmolationManaAcc = value; else _unattached.ImmolationManaAcc = value; }
    }
    internal float ImmolationDamagePerInterval
    {
        get => Member.Entity is { } immolationDamagePerIntervalMember ? immolationDamagePerIntervalMember.ImmolationDamagePerInterval : _unattached.ImmolationDamagePerInterval;
        set { if (Member.Entity is { } immolationDamagePerIntervalMember) immolationDamagePerIntervalMember.ImmolationDamagePerInterval = value; else _unattached.ImmolationDamagePerInterval = value; }
    }
    internal float ImmolationManaDrainedPerSecond
    {
        get => Member.Entity is { } immolationManaDrainedPerSecondMember ? immolationManaDrainedPerSecondMember.ImmolationManaDrainedPerSecond : _unattached.ImmolationManaDrainedPerSecond;
        set { if (Member.Entity is { } immolationManaDrainedPerSecondMember) immolationManaDrainedPerSecondMember.ImmolationManaDrainedPerSecond = value; else _unattached.ImmolationManaDrainedPerSecond = value; }
    }
    internal float ImmolationAreaOfEffect
    {
        get => Member.Entity is { } immolationAreaOfEffectMember ? immolationAreaOfEffectMember.ImmolationAreaOfEffect : _unattached.ImmolationAreaOfEffect;
        set { if (Member.Entity is { } immolationAreaOfEffectMember) immolationAreaOfEffectMember.ImmolationAreaOfEffect = value; else _unattached.ImmolationAreaOfEffect = value; }
    }
    internal bool AvatarAbilityMarker
    {
        get => Member.Entity is { } avatarAbilityMarkerMember ? avatarAbilityMarkerMember.AvatarAbilityMarker : _unattached.AvatarAbilityMarker;
        set { if (Member.Entity is { } avatarAbilityMarkerMember) avatarAbilityMarkerMember.AvatarAbilityMarker = value; else _unattached.AvatarAbilityMarker = value; }
    }
    internal ET.OpenWC3.Game.War3TypeData AvatarBuffObjectData
    {
        get => Member.Entity is { } avatarBuffObjectDataMember ? avatarBuffObjectDataMember.AvatarBuffObjectData : _unattached.AvatarBuffObjectData;
        set { if (Member.Entity is { } avatarBuffObjectDataMember) avatarBuffObjectDataMember.AvatarBuffObjectData = value; else _unattached.AvatarBuffObjectData = value; }
    }
    internal bool AvatarUseMagicImmunityCleanup
    {
        get => Member.Entity is { } avatarUseMagicImmunityCleanupMember ? avatarUseMagicImmunityCleanupMember.AvatarUseMagicImmunityCleanup : _unattached.AvatarUseMagicImmunityCleanup;
        set { if (Member.Entity is { } avatarUseMagicImmunityCleanupMember) avatarUseMagicImmunityCleanupMember.AvatarUseMagicImmunityCleanup = value; else _unattached.AvatarUseMagicImmunityCleanup = value; }
    }
    internal float AvatarBuffDuration
    {
        get => Member.Entity is { } avatarBuffDurationMember ? avatarBuffDurationMember.AvatarBuffDuration : _unattached.AvatarBuffDuration;
        set { if (Member.Entity is { } avatarBuffDurationMember) avatarBuffDurationMember.AvatarBuffDuration = value; else _unattached.AvatarBuffDuration = value; }
    }
    internal float AvatarDamageBonus
    {
        get => Member.Entity is { } avatarDamageBonusMember ? avatarDamageBonusMember.AvatarDamageBonus : _unattached.AvatarDamageBonus;
        set { if (Member.Entity is { } avatarDamageBonusMember) avatarDamageBonusMember.AvatarDamageBonus = value; else _unattached.AvatarDamageBonus = value; }
    }
    internal float AvatarArmorBonus
    {
        get => Member.Entity is { } avatarArmorBonusMember ? avatarArmorBonusMember.AvatarArmorBonus : _unattached.AvatarArmorBonus;
        set { if (Member.Entity is { } avatarArmorBonusMember) avatarArmorBonusMember.AvatarArmorBonus = value; else _unattached.AvatarArmorBonus = value; }
    }
    internal float AvatarHitPointBonus
    {
        get => Member.Entity is { } avatarHitPointBonusMember ? avatarHitPointBonusMember.AvatarHitPointBonus : _unattached.AvatarHitPointBonus;
        set { if (Member.Entity is { } avatarHitPointBonusMember) avatarHitPointBonusMember.AvatarHitPointBonus = value; else _unattached.AvatarHitPointBonus = value; }
    }
    internal bool FarSightAbilityMarker
    {
        get => Member.Entity is { } farSightAbilityMarkerMember ? farSightAbilityMarkerMember.FarSightAbilityMarker : _unattached.FarSightAbilityMarker;
        set { if (Member.Entity is { } farSightAbilityMarkerMember) farSightAbilityMarkerMember.FarSightAbilityMarker = value; else _unattached.FarSightAbilityMarker = value; }
    }
    internal bool FingerOfDeathAbilityMarker
    {
        get => Member.Entity is { } fingerOfDeathAbilityMarkerMember ? fingerOfDeathAbilityMarkerMember.FingerOfDeathAbilityMarker : _unattached.FingerOfDeathAbilityMarker;
        set { if (Member.Entity is { } fingerOfDeathAbilityMarkerMember) fingerOfDeathAbilityMarkerMember.FingerOfDeathAbilityMarker = value; else _unattached.FingerOfDeathAbilityMarker = value; }
    }
    internal bool SoulPreservationAbilityMarker
    {
        get => Member.Entity is { } soulPreservationAbilityMarkerMember ? soulPreservationAbilityMarkerMember.SoulPreservationAbilityMarker : _unattached.SoulPreservationAbilityMarker;
        set { if (Member.Entity is { } soulPreservationAbilityMarkerMember) soulPreservationAbilityMarkerMember.SoulPreservationAbilityMarker = value; else _unattached.SoulPreservationAbilityMarker = value; }
    }
    internal ET.OpenWC3.Game.War3TypeData SoulPreservationBuffData
    {
        get => Member.Entity is { } soulPreservationBuffDataMember ? soulPreservationBuffDataMember.SoulPreservationBuffData : _unattached.SoulPreservationBuffData;
        set { if (Member.Entity is { } soulPreservationBuffDataMember) soulPreservationBuffDataMember.SoulPreservationBuffData = value; else _unattached.SoulPreservationBuffData = value; }
    }
    internal bool SoulPreservationUseMagicImmunityCleanup
    {
        get => Member.Entity is { } soulPreservationUseMagicImmunityCleanupMember ? soulPreservationUseMagicImmunityCleanupMember.SoulPreservationUseMagicImmunityCleanup : _unattached.SoulPreservationUseMagicImmunityCleanup;
        set { if (Member.Entity is { } soulPreservationUseMagicImmunityCleanupMember) soulPreservationUseMagicImmunityCleanupMember.SoulPreservationUseMagicImmunityCleanup = value; else _unattached.SoulPreservationUseMagicImmunityCleanup = value; }
    }
    internal bool DarkConversionAbilityMarker
    {
        get => Member.Entity is { } darkConversionAbilityMarkerMember ? darkConversionAbilityMarkerMember.DarkConversionAbilityMarker : _unattached.DarkConversionAbilityMarker;
        set { if (Member.Entity is { } darkConversionAbilityMarkerMember) darkConversionAbilityMarkerMember.DarkConversionAbilityMarker = value; else _unattached.DarkConversionAbilityMarker = value; }
    }
    internal bool GoldMineAbilityMarker
    {
        get => Member.Entity is { } goldMineAbilityMarkerMember ? goldMineAbilityMarkerMember.GoldMineAbilityMarker : _unattached.GoldMineAbilityMarker;
        set { if (Member.Entity is { } goldMineAbilityMarkerMember) goldMineAbilityMarkerMember.GoldMineAbilityMarker = value; else _unattached.GoldMineAbilityMarker = value; }
    }
    internal bool GoldMinePossessedMarker
    {
        get => Member.Entity is { } goldMinePossessedMarkerMember ? goldMinePossessedMarkerMember.GoldMinePossessedMarker : _unattached.GoldMinePossessedMarker;
        set { if (Member.Entity is { } goldMinePossessedMarkerMember) goldMinePossessedMarkerMember.GoldMinePossessedMarker = value; else _unattached.GoldMinePossessedMarker = value; }
    }
    internal bool SleepAlwaysAbilityMarker
    {
        get => Member.Entity is { } sleepAlwaysAbilityMarkerMember ? sleepAlwaysAbilityMarkerMember.SleepAlwaysAbilityMarker : _unattached.SleepAlwaysAbilityMarker;
        set { if (Member.Entity is { } sleepAlwaysAbilityMarkerMember) sleepAlwaysAbilityMarkerMember.SleepAlwaysAbilityMarker = value; else _unattached.SleepAlwaysAbilityMarker = value; }
    }
    internal bool CreepSleepAbilityMarker
    {
        get => Member.Entity is { } creepSleepAbilityMarkerMember ? creepSleepAbilityMarkerMember.CreepSleepAbilityMarker : _unattached.CreepSleepAbilityMarker;
        set { if (Member.Entity is { } creepSleepAbilityMarkerMember) creepSleepAbilityMarkerMember.CreepSleepAbilityMarker = value; else _unattached.CreepSleepAbilityMarker = value; }
    }
    internal bool WarpAbilityMarker
    {
        get => Member.Entity is { } warpAbilityMarkerMember ? warpAbilityMarkerMember.WarpAbilityMarker : _unattached.WarpAbilityMarker;
        set { if (Member.Entity is { } warpAbilityMarkerMember) warpAbilityMarkerMember.WarpAbilityMarker = value; else _unattached.WarpAbilityMarker = value; }
    }
    internal bool RallyAbilityMarker
    {
        get => Member.Entity is { } rallyAbilityMarkerMember ? rallyAbilityMarkerMember.RallyAbilityMarker : _unattached.RallyAbilityMarker;
        set { if (Member.Entity is { } rallyAbilityMarkerMember) rallyAbilityMarkerMember.RallyAbilityMarker = value; else _unattached.RallyAbilityMarker = value; }
    }
    internal bool ConstructionAbilityMarker
    {
        get => Member.Entity is { } constructionAbilityMarkerMember ? constructionAbilityMarkerMember.ConstructionAbilityMarker : _unattached.ConstructionAbilityMarker;
        set { if (Member.Entity is { } constructionAbilityMarkerMember) constructionAbilityMarkerMember.ConstructionAbilityMarker = value; else _unattached.ConstructionAbilityMarker = value; }
    }
    internal bool HeroAbilityMarker
    {
        get => Member.Entity is { } heroAbilityMarkerMember ? heroAbilityMarkerMember.HeroAbilityMarker : _unattached.HeroAbilityMarker;
        set { if (Member.Entity is { } heroAbilityMarkerMember) heroAbilityMarkerMember.HeroAbilityMarker = value; else _unattached.HeroAbilityMarker = value; }
    }
    internal bool AttackAbilityMarker
    {
        get => Member.Entity is { } attackAbilityMarkerMember ? attackAbilityMarkerMember.AttackAbilityMarker : _unattached.AttackAbilityMarker;
        set { if (Member.Entity is { } attackAbilityMarkerMember) attackAbilityMarkerMember.AttackAbilityMarker = value; else _unattached.AttackAbilityMarker = value; }
    }
    internal bool MoveAbilityMarker
    {
        get => Member.Entity is { } moveAbilityMarkerMember ? moveAbilityMarkerMember.MoveAbilityMarker : _unattached.MoveAbilityMarker;
        set { if (Member.Entity is { } moveAbilityMarkerMember) moveAbilityMarkerMember.MoveAbilityMarker = value; else _unattached.MoveAbilityMarker = value; }
    }
    public UnitLegacy OverlayCc
    {
        get=>GoldMineState.OverlayCc is {} weak&&weak.TryGetTarget(out var unit)?unit:null;
        set=>GoldMineState.OverlayCc=value==null?null:new WeakReference<UnitLegacy>(value);
    }
    public UnitLegacy Underlying84
    {
        get=>GoldMineState.Underlying84 is {} weak&&weak.TryGetTarget(out var unit)?unit:null;
        set=>GoldMineState.Underlying84=value==null?null:new WeakReference<UnitLegacy>(value);
    }
    public bool UsesCastOrderTiming=>true;
    public bool IsCastReady(UnitLegacy target)=>true;
    public (float Point,float Recovery) PrepareCastTiming(UnitLegacy target)
        => AbilityDispatchSystem.PrepareCastTiming(this, target);
    public bool CanInterruptCastPoint=>true;
    public bool HasOrderBehavior=>false;
    public bool IsAttackLaunchModifier=>false;
    public int AttackEffectPriority=>0;
    public bool StopsAttackEffectSelection=>true;
    public void PrepareAttack(UnitLegacy target,Weapon weapon=default) { }
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int id)=>null;

    // Use this shared admission entry for UI, orders and AI. Skill overrides
    // remain responsible for their specific health, class and target-mode rules.

    public bool CheckConfiguredTarget(UnitLegacy target)
        => AbilityOrderDispatch.CheckConfiguredTarget(this, target);
    // Immediate (no-target) order admission, applied before the order is queued.
    // Native targetless abilities resolve their own target at order time and
    // reject the order when nothing eligible exists (Aast 6f3df6e0 -> 0xdd).
    public bool CheckCanTargetDestructable(object target, Vec2 point)
        => AbilityDispatchSystem.CheckCanTargetDestructable(this, target, point);
    public AbilityTargetMode TargetMode => AbilityTargetModeTable.Resolve(this);
    // Some immediate orders (Cannibalize) search their own internal target.
    // Approach that unit without changing the spell's public/event target kind.
    public UnitLegacy ResolveCastApproachTarget(UnitLegacy target, Vec2 point)
        => AbilityOrderDispatch.ResolveCastApproachTarget(this, target, point);
    // Widget spells can approach the target's body without changing the order/event point.
    public Vec2 ResolveCastApproachPoint(object destructable, Vec2 point, Vec2 source) => point;
    public float ExpectedChannelDuration => AbilityValueDispatch.ExpectedChannelDuration(this);
    // Repeated physical work uses the model's natural cycle during the channel.
    public bool RepeatsChannelAnimation => AbilityDispatchSystem.RepeatsChannelAnimation(this);



    internal bool _castPhaseStarted { get => CastState.PhaseStarted; set => CastState.PhaseStarted = value; }
    internal bool _castPreparationNotified { get => CastState.PreparationNotified; set => CastState.PreparationNotified = value; }
    internal int _castSequence { get => CastState.Sequence; set => CastState.Sequence = value; }
    public bool IsCasting { get => CastState.Casting; internal set => CastState.Casting = value; }
    public bool IsChanneling { get => CastState.Channeling; internal set => CastState.Channeling = value; }
    public UnitLegacy ChannelTarget { get => CastState.ChannelTarget; protected set => CastState.ChannelTarget = value; }
    internal void AssignChannelTarget(UnitLegacy value)=>ChannelTarget=value;
    internal UnitLegacy _castTarget { get => CastState.CastTarget; set => CastState.CastTarget = value; }
    internal object _castTargetDestructable { get => CastState.CastTargetDestructable; set => CastState.CastTargetDestructable = value; }
    internal object _castTargetItem { get => CastState.CastTargetItem; set => CastState.CastTargetItem = value; }
    public UnitLegacy CastTarget => CastState.CastTarget;
    public object CastTargetDestructable => CastState.CastTargetDestructable;
    public Vec2 CastPoint { get => CastState.CastPoint; internal set => CastState.CastPoint = value; }

    // 同步施法入口供触发器/测试使用。正常订单会拆成 StartCast + CompleteCast，
    // 在 UnitData.castpt 结束后才进入 CAST/EFFECT 阶段。


    // Orders capture the requested direction before entering the queue. A later
    // type change must not turn an old forward morph into a reverse morph.
    public int ResolveCastOrderId(int requested) => AbilityValueDispatch.ResolveCastOrderId(this, requested);
    public bool CheckCastOrder(int orderId) => AbilityOrderDispatch.CheckCastOrder(this, orderId);
    public int CastOrderId { get => CastState.CastOrderId; internal set => CastState.CastOrderId = value; }
    // Native idle autocast sets bit200000 for the issued request, separately
    // from the bit80000 toggle. Preserve it through effect even if toggled off.
    public bool IsAutomaticCastRequest { get => CastState.AutomaticCastRequest; internal set => CastState.AutomaticCastRequest = value; }












    public bool CompleteCast(bool deferFinish = false) => AbilitySystem.CompleteCast(this, deferFinish);

    protected bool EffectEventBeforePayment => AbilityDispatchSystem.EffectEventBeforePayment(this);
    internal bool EffectBeforePaymentAccess => EffectEventBeforePayment;
    protected bool SpawnSpecialArtsOnCast => AbilityValueDispatch.SpawnSpecialArtsOnCast(this);
    internal bool SpawnSpecialArtsOnCastAccess => SpawnSpecialArtsOnCast;
    protected bool SpawnTargetArtsOnCast => AbilityValueDispatch.SpawnTargetArtsOnCast(this);
    internal bool SpawnTargetArtsOnCastAccess => SpawnTargetArtsOnCast;

    // Presentation for successful instant item children that bypass Begin/CompleteCast.
    // Do not synthesize spell events, costs, orders or cooldowns for permanent bonuses.


    protected float ObjectDataArtLifeSpan => AbilityValueDispatch.ObjectDataArtLifeSpan(this);
    protected internal float ObjectDataArtLifeSpanAccess => ObjectDataArtLifeSpan;
    public void PlayInstantItemEffect(UnitLegacy target, Vec2 point) => AbilitySystem.PlayInstantItemEffect(this, target, point);
    internal void SpawnAttachedArts(IReadOnlyList<string> arts, UnitLegacy target, IReadOnlyList<string> attachments,
        IReadOnlyList<string> exclude = null, string excludeAttachment = null)
        => AbilitySystem.SpawnAttachedArts(this, arts, target, attachments, exclude, excludeAttachment);
    protected void SpawnAttachedArt(string art, UnitLegacy target, IReadOnlyList<string> attachments, float lifeSpan)
        => AbilitySystem.SpawnAttachedArt(this, art, target, attachments, lifeSpan);
    internal void SpawnSpecialArts(UnitLegacy target) => AbilitySystem.SpawnSpecialArts(this, target);
    protected UnitLegacy ResolveSpecialArtTarget(string art, UnitLegacy target) => AbilitySystem.ResolveSpecialArtTarget(this, art, target);
    internal void SpawnPointArts(IReadOnlyList<string> arts, Vec2 point, IReadOnlyList<string> exclude = null)
        => AbilitySystem.SpawnPointArts(this, arts, point, exclude);
    public void OnChannel(UnitLegacy target, Vec2 point) { }
    public void OnEffectDestructable(object target, Vec2 point)
        => AbilityDispatchSystem.OnEffectDestructable(this, target, point);
    internal void OnEffectDestructableDefault(Vec2 point) => AbilityDispatchSystem.OnEffect(this, null, point);
















    internal void InvokeOnCastFinished(bool interrupted, bool successful) => AbilityDispatchSystem.OnCastFinished(this, interrupted, successful);
    public void OnCancelFromQueue() { }   // 从订单队列取消(引导中断退蓝等)
    public void OnSetUnitType() => AbilityDispatchSystem.OnSetUnitType(this);        // 单位变形后技能重挂(德鲁伊变身)
    public bool CheckBeforeQueue(UnitLegacy target, Vec2 point, int orderId)
        => AbilityOrderDispatch.CheckBeforeQueue(this, target, point, orderId);
    public bool CheckBeforeQueue(UnitLegacy target, Vec2 point)
        => AbilityOrderDispatch.CheckBeforeQueue(this, target, point);  // 入队前响应(autocast 切换不真正入队返回 false)

    // 67dc40: immediate observers (1), then fixed priority buckets (2..8).
    // Custom host observers retain the immediate callback by default.
    public int IncomingDamagePriority => AbilityDispatchSystem.IncomingDamagePriority(this);
    internal int IncomingDamagePriorityDefault => _incomingDamagePriority;
    public bool ApplyIncomingDamage(ref DamageData d)
    { AbilityDispatchSystem.ModifyIncomingDamage(this, ref d);return false; }
    public void ModifyNativeDamagePacket(ref DamageData d) { } // before type/ethereal amplification
    public float ModifyFinalDamage(float trueDamage, ref DamageData d) => trueDamage; // 5d 终伤修改
    public void OnDamaged(ref DamageData d, float dealt) => AbilityDispatchSystem.OnDamaged(this, ref d, dealt);                        // 5e 受击(荆棘/冰甲)
    public void OnCombatAlarm(UnitLegacy attacker, UnitLegacy protectedUnit)
        => AbilityDispatchSystem.OnCombatAlarm(this, attacker, protectedUnit);
    public bool ReceivesPlayerCombatAlarm => AbilityDispatchSystem.ReceivesPlayerCombatAlarm(this);
    // Native Web +450 rejects ability traits +18c or +19c, not all stuns.
    public bool BlocksWebAutoCast => AbilityDispatchSystem.BlocksWebAutoCast(this);


    public bool CheckCastAvailability() => AbilitySystem.CheckCastAvailability(this);
    public SpellTargetSnapshot ToSpellTargetSnapshot() => AbilitySystem.ToSpellTargetSnapshot(this);
    public bool CheckTarget(UnitLegacy target, Vec2 point) => AbilitySystem.CheckTarget(this, target, point);
    public EventTargetKind ResolveTargetKind(UnitLegacy target, Vec2 point) => AbilitySystem.ResolveTargetKind(this, target, point);
    public void Begin(UnitLegacy target, Vec2 point) => AbilitySystem.Begin(this, target, point);
    public void StartCast(UnitLegacy target, Vec2 point, int orderId = 0, bool automatic = false) => AbilitySystem.StartCast(this, target, point, orderId, automatic);
    public void StartCastDestructable(object target, Vec2 point) => AbilitySystem.StartCastDestructable(this, target, point);
    public void BeginItem(object target, Vec2 point) => AbilitySystem.BeginItem(this, target, point);
    public void CompleteCastRecovery() => AbilitySystem.CompleteCastRecovery(this);
    public void FinishChannel(bool interrupted) => AbilitySystem.FinishChannel(this, interrupted);
    public void CancelCast() => AbilitySystem.CancelCast(this);

    internal void StartCastCore(UnitLegacy target, object destructableTarget, Vec2 point, int orderId = 0, bool automatic = false, object itemTarget = null)
        => AbilitySystem.StartCastCore(this, target, destructableTarget, point, orderId, automatic, itemTarget);
    void NotifyCastPreparation() => AbilitySystem.NotifyCastPreparation(this);
    public bool BeginCastPhase() => AbilitySystem.BeginCastPhase(this);
    internal void FinishCast(bool interrupted, bool successful) => AbilitySystem.FinishCast(this, interrupted, successful);



    public void BindObjectData(string rawcode, ET.OpenWC3.Game.War3TypeData data, int initialLevel = 1, bool learnable = false)
        => AbilityDataSystem.BindObjectData(this, rawcode, data, initialLevel, learnable);
    public void RefreshRuntimeObjectData(ET.OpenWC3.Game.War3TypeData data) => AbilityDataSystem.RefreshRuntimeObjectData(this, data);
    public string GetLevelString(string field, int dataPointer = 0, string fallback = "")
        => AbilityDataSystem.GetLevelString(this, field, dataPointer, fallback);
    public float GetLevelFloat(string field, int dataPointer = 0, float fallback = 0f)
        => AbilityDataSystem.GetLevelFloat(this, field, dataPointer, fallback);
    public TargetFlags GetLevelTargets() => AbilityDataSystem.GetLevelTargets(this);
    protected float GetLevelFloatAt(string field, int level, int dataPointer = 0, float fallback = 0f)
        => AbilityDataSystem.GetLevelFloatAt(this, field, level, dataPointer, fallback);
    public int GetLevelInt(string field, int dataPointer = 0, int fallback = 0)
        => AbilityDataSystem.GetLevelInt(this, field, dataPointer, fallback);
}
