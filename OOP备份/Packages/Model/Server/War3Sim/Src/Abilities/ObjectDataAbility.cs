﻿using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;
namespace ET.OpenWC3;

// Ability instance backed by map object data. Its actual effect may be supplied by JASS triggers;
// the engine still owns level, mana, cooldown, range and spell event lifecycle.


public sealed class ObjectDataAbility : Ability
{
    public ObjectDataAbility() { }
    public ObjectDataAbility(ET.OpenWC3.Game.War3ObjectData objects) { _unattached.ObjectsSource = objects; }
    public ObjectDataAbility(int incomingDamagePriority) { _incomingDamagePriority = incomingDamagePriority; }
    public int SkinAttempt { get => HardenedSkinAttempt; set => HardenedSkinAttempt = value; }
    public byte ConnectorId { get => WarpState.ConnectorId; set => WarpState.ConnectorId = value; }
    public float HalfWidth { get => WarpState.HalfWidth; internal set => WarpState.HalfWidth = value; }
    public float HalfHeight { get => WarpState.HalfHeight; internal set => WarpState.HalfHeight = value; }
    public Vec2 Destination => ConnectorId != 0 && Owner?.WaygateConfigured == true ? Owner.WaygateDestination : default;
    public bool Active => ConnectorId != 0 && Owner?.WaygateActive == true;
    public ref HeroStat Str => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Str;
    public ref HeroStat Agi => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Agi;
    public ref HeroStat Int => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Int;
    public PrimaryAttr Primary
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Primary;
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Primary = value;
    }
    public int HeroLevel
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).HeroLevel;
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).HeroLevel = value;
    }
    public int Xp
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Xp;
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Xp = value;
    }
    public int SkillPoints
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).SkillPoints;
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).SkillPoints = value;
    }
    public int MaximumLevel => Owner?.World?.GameplayConfigOrNull?.MaxHeroLevel
        ?? War3GameplayConfig.Default.MaxHeroLevel;
    public bool XpSuspended
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).XpSuspended;
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).XpSuspended = value;
    }
    public bool AwaitingRevive
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).AwaitingRevive;
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).AwaitingRevive = value;
    }
    public bool Reviving
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Reviving;
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Reviving = value;
    }
    public UnitLegacy Altar
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Altar;
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Altar = value;
    }
    public float ReviveLifeFactor => (Owner?.World?.GameplayConfig ?? War3GameplayConfig.Default).HeroReviveLifeFactor;
    public float PrimaryAttackDamageBonus => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedDamage(this);
    public float MovementSpeedBonus => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedMoveSpeed(this);
    public void BeginAwaitRevive()=>ET.OpenWC3.Game.HeroAbilityStateSystem.BeginAwaitRevive(this);
    public bool StartRevive(UnitLegacy altar,bool notifyStarted=true)=>ET.OpenWC3.Game.HeroAbilityStateSystem.StartRevive(this,altar,notifyStarted);
    public void NotifyReviveStarted()=>ET.OpenWC3.Game.HeroAbilityStateSystem.NotifyReviveStarted(this);
    public void CancelRevive()=>ET.OpenWC3.Game.HeroAbilityStateSystem.CancelRevive(this);
    public bool CompleteRevive(bool awaken=false)=>ET.OpenWC3.Game.HeroAbilityStateSystem.CompleteRevive(this,awaken);
    public bool ForceRevive(Vec2 position,bool showEffects)=>ET.OpenWC3.Game.HeroAbilityStateSystem.ForceRevive(this,position,showEffects);
    public void ApplyAttributeBonus(int strength,int agility,int intelligence)=>ET.OpenWC3.Game.HeroAbilityStateSystem.ApplyAttributeBonus(this,strength,agility,intelligence);
    public void Recalculate()=>ET.OpenWC3.Game.HeroAbilityStateSystem.Recalculate(this);
    public void AddXp(int xp,bool suppressVisual=false)=>ET.OpenWC3.Game.HeroAbilityStateSystem.AddXp(this,xp,suppressVisual);
    public void AddScriptXp(int xp,bool suppressVisual=false)=>ET.OpenWC3.Game.HeroAbilityStateSystem.AddScriptXp(this,xp,suppressVisual);
    public void AddKillExperience(float share,bool neutralOwner)=>ET.OpenWC3.Game.HeroAbilityStateSystem.AddKillExperience(this,share,neutralOwner);
    public int RemainingSkillCapacity()=>ET.OpenWC3.Game.HeroAbilityStateSystem.RemainingSkillCapacity(this);
    public void ApplyHeroExperienceDelta(int delta,bool suppressVisual=false)=>ET.OpenWC3.Game.HeroAbilityStateSystem.ApplyHeroExperienceDelta(this,delta,suppressVisual);
    public bool ModifySkillPoints(int delta)=>ET.OpenWC3.Game.HeroAbilityStateSystem.ModifySkillPoints(this,delta);
    public bool LearnSkill(Ability ab)=>ET.OpenWC3.Game.HeroAbilityStateSystem.LearnSkill(this,ab);
    public bool CanLearnSkill(Ability ab)=>ET.OpenWC3.Game.HeroAbilityStateSystem.CanLearnSkill(this,ab);
    internal AttackAbilityPhase phase { get => AttackState.Phase; set => AttackState.Phase = value; }
    public bool IsWinding => phase == AttackAbilityPhase.Winding;
    public bool IsBackswing => backswingRemaining > 0f;
    internal AttackTiming swingTiming { get => AttackState.SwingTiming; set => AttackState.SwingTiming = value; }
    internal float windupRemaining { get => AttackState.WindupRemaining; set => AttackState.WindupRemaining = value; }
    internal float cooldownRemaining { get => AttackState.CooldownRemaining; set => AttackState.CooldownRemaining = value; }
    public bool CoolingDown => cooldownRemaining > 0f;
    internal float backswingRemaining { get => AttackState.BackswingRemaining; set => AttackState.BackswingRemaining = value; }
    internal Weapon weapon { get => AttackState.Weapon; set => AttackState.Weapon = value; }
    public void CommitAttackCooldown(AttackTiming timing) => CAbilityAttackSystem.CommitAttackCooldown(this, timing);
    public float MovementRange(UnitLegacy target) => CAbilityAttackSystem.MovementRange(this, target);
    internal bool CanRetainTargetOrder(COrderTarget incoming) => CAbilityAttackSystem.CanRetainTargetOrder(this, incoming);
    internal void ClearRetaliationAlarm() => CAbilityAttackSystem.ClearRetaliationAlarm(this);
    internal bool ChaseIsMovingWith(MovementGroup group) => CAbilityAttackSystem.ChaseIsMovingWith(this, group);
    public void Reset() => CAbilityAttackSystem.Reset(this);
    public UnitLegacy EngagedTarget { get => AttackState.EngagedTarget; set => AttackState.EngagedTarget = value; }
    public bool TargetBecameUnreachable { get => AttackState.TargetBecameUnreachable; set => AttackState.TargetBecameUnreachable = value; }
    internal MovementExecution Chase { get => AttackState.Chase; set => AttackState.Chase = value; }
    internal bool ChaseStarted { get => AttackState.ChaseStarted; set => AttackState.ChaseStarted = value; }
    internal HashSet<UnitLegacy> IgnoredChaseTarget { get => AttackState.IgnoredChaseTarget; set => AttackState.IgnoredChaseTarget = value; }
    internal UnitLegacy RetaliationTarget { get => AttackState.RetaliationTarget; set => AttackState.RetaliationTarget = value; }
    public MovementExecution ActiveChase => ChaseStarted ? Chase : default;
    internal bool TryArmGuardReturn(UnitLegacy u, COrder command) => CAbilityAttackSystem.TryArmGuardReturn(this, u, command);
    public bool Execute(UnitLegacy target, float dt) => CAbilityAttackSystem.Execute(this, target, dt);
    internal World _guardTimerWorld { get => AttackState.GuardTimerWorld; set => AttackState.GuardTimerWorld = value; }
    internal COrder _guardCommand { get => AttackState.GuardCommand; set => AttackState.GuardCommand = value; }
    internal bool _guardCallbackDelivered { get => AttackState.GuardCallbackDelivered; set => AttackState.GuardCallbackDelivered = value; }
    internal ref int _guardFlags20 => ref AttackState.GuardFlags20;
    internal bool TryArmRootReturn(UnitLegacy unit, COrder command) => CAbilityAttackSystem.TryArmRootReturn(this, unit, command);
    internal void ArmGuardReturn(COrder command) => CAbilityAttackSystem.ArmGuardReturn(this, command);
    internal void DeliverGuardTimer(uint word) => CAbilityAttackSystem.DeliverGuardTimer(this, word);
    internal bool OwnsGuardReturn(COrder command) => CAbilityAttackSystem.OwnsGuardReturn(this, command);
    internal bool GuardReturnDelivered(COrder command) => CAbilityAttackSystem.GuardReturnDelivered(this, command);
    internal void DetachGuardCommand(COrder command) => CAbilityAttackSystem.DetachGuardCommand(this, command);
    internal void RemoveGuardTimer() => CAbilityAttackSystem.RemoveGuardTimer(this);
    public bool HasPendingExecution => _targetExecution != null;
    internal TargetAttackExecution _targetExecution { get => AttackState.TargetExecution; set => AttackState.TargetExecution = value; }
    public void RestartAcquisition(UnitLegacy unit) => CAbilityAttackSystem.RestartAcquisition(this, unit);
    public bool ExecuteAttack(UnitLegacy unit, float dt) => CAbilityAttackSystem.Execute(this, unit, dt);
    public void ResetAttack() => CAbilityAttackSystem.Reset(this);
    internal bool OwnsTargetOrder(COrder command) => CAbilityAttackSystem.OwnsTargetOrder(this, command);
    public MovementExecution ChaseFor(COrder command) => CAbilityAttackSystem.ChaseFor(this, command);
    internal void BeginTargetOrder(COrderTarget command) => CAbilityAttackSystem.BeginTargetOrder(this, command);
    internal COrder ExecuteTargetOrder(COrderTarget command, float dt) => CAbilityAttackSystem.ExecuteTargetOrder(this, command, dt);
    internal bool RetargetTargetOrder(COrderTarget command, UnitLegacy source) => CAbilityAttackSystem.RetargetTargetOrder(this, command, source);
    internal void EndTargetOrder(COrderTarget command, bool interrupted) => CAbilityAttackSystem.EndTargetOrder(this, command, interrupted);
    internal void BindTargetRequest(COrderTarget command) => command.BindTargetRequest(this);
    internal void UnbindTargetRequest(COrderTarget command) => command.UnbindTargetRequest(this);
    internal void ApplyOnRemove()
    {
        if (_followCommand != null) EndFollow(_followCommand, interrupted: true);
        if (_holdCommand != null) EndHold(_holdCommand, interrupted: true);
        if (_moveCommand != null) EndMove(_moveCommand, interrupted: true);
        if (_patrolCommand != null) EndPatrol(_patrolCommand, interrupted: true);
        if (_patrolRequest != null) EndPatrol(_patrolRequest, interrupted: true);
        if (_pointAttack != null) EndPointAttack(_pointAttack.Command, interrupted: true);
    }
    internal bool MovementDisabled
    {
        get => MoveAbilityStateSystem.MovementDisabled(this);
        set => MoveAbilityStateSystem.SetMovementDisabled(this, value);
    }
    public uint Flags20 { get => MoveState.Flags20; set => MoveState.Flags20 = value; }
    public bool IsHolding => (Flags20 & 0x200) != 0;
    internal COrder _holdCommand { get => MoveState.HoldCommand; set => MoveState.HoldCommand = value; }
    internal COrderTarget _holdAttack { get => MoveState.HoldAttack; set => MoveState.HoldAttack = value; }
    internal COrderPoint _moveCommand { get => MoveState.MoveCommand; set => MoveState.MoveCommand = value; }
    internal MovementExecution _movement { get => MoveState.Movement; set => MoveState.Movement = value; }
    internal int _moveProgressTick { get => MoveState.MoveProgressTick; set => MoveState.MoveProgressTick = value; }
    internal float _moveMinDistance { get => MoveState.MoveMinDistance; set => MoveState.MoveMinDistance = value; }
    internal Vec2 _moveProgressPosition { get => MoveState.MoveProgressPosition; set => MoveState.MoveProgressPosition = value; }
    internal COrderPoint _patrolCommand { get => MoveState.PatrolCommand; set => MoveState.PatrolCommand = value; }
    internal COrderTarget _patrolLeg { get => MoveState.PatrolLeg; set => MoveState.PatrolLeg = value; }
    internal COrderPoint _patrolRequest { get => MoveState.PatrolRequest; set => MoveState.PatrolRequest = value; }
    internal COrderPoint _initialPatrolCycle { get => MoveState.InitialPatrolCycle; set => MoveState.InitialPatrolCycle = value; }
    internal bool _patrolDeferred { get => MoveState.PatrolDeferred; set => MoveState.PatrolDeferred = value; }
    internal Func<bool> _availabilityQuery { get => MoveState.AvailabilityQuery; set => MoveState.AvailabilityQuery = value; }
    internal System.Runtime.CompilerServices.ConditionalWeakTable<COrderTarget, PointAttackExecution> _pointExecutions => MoveState.PointExecutions;
    internal PointAttackExecution _pointAttack { get => MoveState.PointAttack; set => MoveState.PointAttack = value; }
    internal bool RecoverFailedAttackPath(UnitLegacy previous) => CAbilityMoveSystem.RecoverFailedAttackPath(this, previous);
    internal int OrderEntryError(COrder command) => CAbilityMoveSystem.OrderEntryError(this, command);
    internal int OrderEntryError(int order, bool point = false) => CAbilityMoveSystem.OrderEntryError(this, order, point);
    internal void BeginInitialPatrol(COrderPoint request) => CAbilityMoveSystem.BeginInitialPatrol(this, request);
    internal COrder ExecuteInitialPatrol(COrderPoint request) => CAbilityMoveSystem.ExecuteInitialPatrol(this, request);
    public MovementExecution ActiveMoverFor(COrder command) =>
        ReferenceEquals(command, _followCommand) ? _followMovement
        : command is COrderTarget attackPoint && attackPoint.IsPointAttackCommand() ? PointAttackMover(attackPoint)
        : ReferenceEquals(command?.AsPointOrder(), _moveCommand) ? _movement
        : ReferenceEquals(command?.AsPointOrder(), _patrolCommand) ? _patrolLeg?.ActiveMover() ?? default : default;
    internal void BeginPatrol(COrderPoint command) => CAbilityMoveSystem.BeginPatrol(this, command);
    internal COrder ExecutePatrol(COrderPoint command, float dt) => CAbilityMoveSystem.ExecutePatrol(this, command, dt);
    internal void EndPatrol(COrder command, bool interrupted) => CAbilityMoveSystem.EndPatrol(this, command, interrupted);
    internal void BeginMove(COrderPoint command) => CAbilityMoveSystem.BeginMove(this, command);
    internal COrder ExecuteMove(COrderPoint command, float dt) => CAbilityMoveSystem.ExecuteMove(this, command, dt);
    internal void EndMove(COrder command, bool interrupted) => CAbilityMoveSystem.EndMove(this, command, interrupted);
    internal void BeginHold(COrder command) => CAbilityMoveSystem.BeginHold(this, command);
    internal COrder ExecuteHold(COrder command, float dt) => CAbilityMoveSystem.ExecuteHold(this, command, dt);
    internal void EndAttack(bool interrupted) => CAbilityMoveSystem.EndAttack(this, interrupted);
    internal void EndHold(COrder command, bool interrupted) => CAbilityMoveSystem.EndHold(this, command, interrupted);
    public void ReactFollowTargetHidden(UnitLegacy source) => CAbilityMoveSystem.ReactFollowTargetHidden(this, source);
    public void ReactFollowTargetOwnerChanged(UnitLegacy source) => CAbilityMoveSystem.ReactFollowTargetOwnerChanged(this, source);
    internal void BeginFollow(COrderTarget command) => CAbilityMoveSystem.BeginFollow(this, command);
    internal COrder ExecuteFollow(COrderTarget command, float dt) => CAbilityMoveSystem.ExecuteFollow(this, command, dt);
    internal void EndFollow(COrderTarget command, bool interrupted) => CAbilityMoveSystem.EndFollow(this, command, interrupted);
    UnitAbilityFollowState ExistingFollowState => Owner == null ? null : Owner.EcsUnit?.GetComponent<UnitAbilityFollowState>();
    UnitAbilityFollowState EnsureFollowState()
    {
        UnitAbilityFollowState state = ExistingFollowState;
        if (state != null) return state;
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        if (unit == null) return null;
        state = unit.AddComponent<UnitAbilityFollowState>();
        return state;
    }
    internal COrderTarget _followCommand { get => ExistingFollowState?.FollowCommand ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowCommand = value; } }
    internal UnitLegacy _followTarget { get => ExistingFollowState?.FollowTarget ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowTarget = value; } }
    internal MovementExecution _followMovement { get => ExistingFollowState?.FollowMovement ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowMovement = value; } }
    internal CPathingFootprint? _followFootprint { get => ExistingFollowState?.FollowFootprint; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowFootprint = value; } }
    internal bool _followKeepsTarget { get => ExistingFollowState?.FollowKeepsTarget ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowKeepsTarget = value; } }
    internal bool _followMobileTarget { get => ExistingFollowState?.FollowMobileTarget ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowMobileTarget = value; } }
    internal bool _followAtRange { get => ExistingFollowState?.FollowAtRange ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowAtRange = value; } }
    internal bool _followPointFallback { get => ExistingFollowState?.FollowPointFallback ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowPointFallback = value; } }
    internal Vec2? _followWarpDestination { get => ExistingFollowState?.FollowWarpDestination ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpDestination = value; } }
    internal Vec2 _followWarpConnector { get => ExistingFollowState?.FollowWarpConnector ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpConnector = value; } }
    internal bool _followWarpSecond { get => ExistingFollowState?.FollowWarpSecond ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowWarpSecond = value; } }
    internal float _followRange { get => ExistingFollowState?.FollowRange ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowRange = value; } }
    internal float _followPersistentRange { get => ExistingFollowState?.FollowPersistentRange ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowPersistentRange = value; } }
    internal bool _followTargetSubscribed { get => ExistingFollowState?.FollowTargetSubscribed ?? default; set { UnitAbilityFollowState s = EnsureFollowState(); if (s != null) s.FollowTargetSubscribed = value; } }
    internal PointAttackExecution PointState(COrderTarget command) =>
        command != null && _pointExecutions.TryGetValue(command, out var state) ? state : null;
    internal bool OwnsPointAttack(COrderTarget command) => ReferenceEquals(_pointAttack?.Command, command) && _pointAttack != null;
    public MovementExecution PointAttackMover(COrderTarget command) => OwnsPointAttack(command) ? _pointAttack.ActiveMover : default;
    public MovementExecution PointAttackTerminal(COrderTarget command) => PointState(command)?.DiagnosticTerminalMover ?? default;
    public MovementExecution PointAttackTravel(COrderTarget command) => PointState(command)?.DiagnosticTravelMover ?? default;
    public AttackMoveCursorSource PointAttackCursor(COrderTarget command) =>
        OwnsPointAttack(command) ? _pointAttack.DiagnosticCursorSource : AttackMoveCursorSource.Terminal;
    public UnitLegacy PointEngagedTarget(COrderTarget command) => OwnsPointAttack(command) ? _pointAttack.EngagedTarget : null;
    public Vec2 PointStrategicPoint(COrderTarget command) => OwnsPointAttack(command) ? _pointAttack.StrategicPoint : command.RequestMoveTarget();
    public UnitLegacy PointStrategicTarget(COrderTarget command) => OwnsPointAttack(command) ? _pointAttack.StrategicTarget : command.RequestStrategicTarget();
    public bool PointIsMovingWith(COrderTarget command, MovementGroup group) => OwnsPointAttack(command) && _pointAttack.IsMovingWith(group);
    public bool PointIsEngagedWith(COrderTarget command, UnitLegacy target) => OwnsPointAttack(command) && _pointAttack.IsEngagedWith(target);
    public bool RetargetPointObjective(COrderTarget command, UnitLegacy target)
    {
        if (!OwnsPointAttack(command)) return false;
        _pointAttack.RetargetCaptainObjective(target); return true;
    }
    internal void BeginPointAttack(COrderTarget command) => CAbilityMoveSystem.BeginPointAttack(this, command);
    internal COrder ExecutePointAttack(COrderTarget command, float dt) => CAbilityMoveSystem.ExecutePointAttack(this, command, dt);
    public bool RetargetPointFromDamage(COrderTarget command, UnitLegacy source) => CAbilityMoveSystem.RetargetPointFromDamage(this, command, source);
    public void EndPointAttack(COrderTarget command, bool interrupted) => CAbilityMoveSystem.EndPointAttack(this, command, interrupted);
    internal void BindPointRequest(COrderTarget command) => PointRequestRegistry.Bind(command, this);
    internal void RecordPointTerminal(COrderTarget command, MovementExecution terminal) => PointRequestRegistry.RecordTerminal(command, terminal);
    public static ObjectDataAbility StasisTrapTrigger(ET.OpenWC3.Game.War3ObjectData objects,
        Ability source, float activation, float detection, float radius,
        float normalDuration, float heroDuration)
    {
        ObjectDataAbility ability = new(objects);
        ability.StasisTrapTriggerMarker = true;
        ability.StasisTrapSource = source;
        ability.StasisTrapActivation = activation;
        ability.StasisTrapDetection = detection;
        ability.StasisTrapRadius = radius;
        ability.StasisTrapNormalDuration = normalDuration;
        ability.StasisTrapHeroDuration = heroDuration;
        ability.StasisTrapTargets = source.HasConfiguredTargets ? source.ConfiguredTargets :
            TargetFlags.Ground | TargetFlags.Enemy | TargetFlags.Alive | TargetFlags.Vulnerable;
        ability.StasisTrapDetonateTick = -1;
        return ability;
    }
    public static ObjectDataAbility DeathCoil()
    {
        ObjectDataAbility ability = new();
        ability.ChecksSpellBlockOnImpact = true;
        return ability;
    }
    public static ObjectDataAbility OrbOfAnnihilation()
    {
        ObjectDataAbility ability = new();
        ability.AutoCastActive = true;
        return ability;
    }
    public static ObjectDataAbility DispelMagic(bool area)
    {
        ObjectDataAbility ability = new();
        ability.DispelMagicArea = area;
        return ability;
    }
    public static ObjectDataAbility Detect(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.HasPersistentCasterArts = true;
        ability.DetectionPlayer = -1;
        return ability;
    }
    public static ObjectDataAbility PhoenixFire(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.NativeCommandProviderEmpty = true;
        return ability;
    }
    public static ObjectDataAbility TownPortal(Func<UnitLegacy,Vec2,Vec2?> landingResolver, Action<bool> completed)
    {
        ObjectDataAbility ability = new();
        ability.TownPortalLandingResolver = landingResolver;
        ability.TownPortalCompleted = completed;
        return ability;
    }
    public static ObjectDataAbility LegacyAura(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability._isPassiveOverride = true;
        ability.HasPersistentTargetArts = true;
        return ability;
    }
    public static ObjectDataAbility LegacyAura(ET.OpenWC3.Game.War3ObjectData objects, string orderId)
    {
        ObjectDataAbility ability = LegacyAura(objects);
        ability.OrderId = orderId;
        return ability;
    }
    public static ObjectDataAbility FlatAura()
    {
        ObjectDataAbility ability = new();
        ability._isPassiveOverride = true;
        ability.HasPersistentTargetArts = true;
        return ability;
    }
    public static ObjectDataAbility VenomSpear(ET.OpenWC3.Game.War3ObjectData objects, bool slowPoisonStacking)
    {
        ObjectDataAbility ability = new(objects);
        ability.VenomSpearSlowPoisonStacking = slowPoisonStacking;
        return ability;
    }
    public static ObjectDataAbility OrbAttack(ET.OpenWC3.Game.War3ObjectData objects, ET.OpenWC3.Game.RuntimeOrbKind kind)
    {
        ObjectDataAbility ability = new(objects);
        ability.OrbAttackMarker = true;
        ability.OrbAttackKind = kind;
        return ability;
    }
    public static ObjectDataAbility AttackModOrb(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.AttackModOrbMarker = true;
        return ability;
    }
    public static ObjectDataAbility PhoenixEgg(ET.OpenWC3.Game.War3ObjectData objects, UnitLegacy summoner = null)
    {
        ObjectDataAbility ability = new(objects);
        ability._isPassiveOverride = true;
        ability.NativeCommandProviderEmpty = true;
        ability.PhoenixEggAbilityMarker = true;
        ability.PhoenixEggSummoner = summoner;
        return ability;
    }
    public static ObjectDataAbility GoldMineOverlay(ET.OpenWC3.Game.War3ObjectData objects,
        int neutralPlayerId,int neutralTeam,ET.OpenWC3.War3Formats.PathingTextureMask neutralPathing,
        Vec2 position,float facing,int resources,
        string neutralType=GoldMineIdentity.NeutralType)
    {
        ObjectDataAbility ability = new(objects);
        ability.GoldMineOverlayMarker = true;
        ability.GoldMineOverlayNeutralPlayerId = neutralPlayerId;
        ability.GoldMineOverlayNeutralTeam = neutralTeam;
        ability.GoldMineOverlayNeutralPathing = neutralPathing;
        ability.GoldMineOverlayPosition = position;
        ability.GoldMineOverlayFacing = facing;
        ability.GoldMineOverlaySnapshotResources = resources;
        ability.GoldMineOverlayNeutralType = neutralType;
        return ability;
    }
    public static ObjectDataAbility GoldMineOverlay(ET.OpenWC3.Game.War3ObjectData objects,UnitLegacy source)
    {
        ObjectDataAbility ability = GoldMineOverlay(objects,source.PlayerId,source.Team,source.PathingTexture,
            source.Pos,source.Facing,source.ResourceAmount,source.TypeId);
        ability.GoldMineOverlayWorld = source.World;
        ability.GoldMineOverlaySource = source;
        return ability;
    }
    public static ObjectDataAbility LavaSpawnSplit(ET.OpenWC3.Game.War3ObjectData objects,float delay,int attackCount,
        float hpFactor,float durationBonus,int generations,float splitDistance,
        ET.OpenWC3.Game.RuntimeLavaMissileSettings missile,TargetFlags targets,int? initialGenerations=null)
    {
        ObjectDataAbility ability = new(objects);
        ability.LavaSpawnSplitMarker = true;
        ability.LavaSplitDelay = delay;
        ability.LavaSplitAttackCount = attackCount;
        ability.LavaSplitHpFactor = hpFactor;
        ability.LavaSplitDurationBonus = durationBonus;
        ability.LavaSplitGenerations = generations;
        ability.LavaSplitDistance = splitDistance;
        ability.LavaSplitMissile = missile;
        ability.LavaSplitTargets = targets;
        ability.LavaSplitInitialGenerations = initialGenerations ?? generations;
        return ability;
    }
    public static ObjectDataAbility Couple(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.CoupleAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility CargoHold()
    {
        ObjectDataAbility ability = new();
        ability.CargoHoldAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility CargoLoad()
    {
        ObjectDataAbility ability = new();
        ability.CargoLoadAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility CargoDrop(bool instant = false)
    {
        ObjectDataAbility ability = new();
        ability.CargoDropAbilityMarker = true;
        ability.CargoDropInstant = instant;
        return ability;
    }
    public static ObjectDataAbility MeatCargo()
    {
        ObjectDataAbility ability = new();
        ability.MeatCargoAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility MeatLoad()
    {
        ObjectDataAbility ability = new();
        ability.MeatLoadAbilityMarker = true;
        ability.AutoCastPreemptsOrders = false;
        return ability;
    }
    public static ObjectDataAbility MeatDrop()
    {
        ObjectDataAbility ability = new();
        ability.MeatDropAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility SpellBook(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability._isPassiveOverride = false;
        ability.SpellBookAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility LocustSwarm(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.LocustSwarmAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility LocustSwarmAgent(ObjectDataAbility source, UnitLegacy caster,
        float factor, float threshold, float area, int? maximumUnitsPerTarget = null)
    {
        ObjectDataAbility ability = new();
        ability.LocustSwarmAgentMarker = true;
        ability.LocustSwarmAgentSource = source;
        ability.LocustSwarmAgentCaster = caster;
        ability.LocustSwarmAgentFactor = factor;
        ability.LocustSwarmAgentThreshold = threshold;
        ability.LocustSwarmAgentArea = area;
        ability.LocustSwarmAgentMaximumUnitsPerTarget = maximumUnitsPerTarget ?? source.GetLevelInt("DataC",0,0);
        return ability;
    }
    public static ObjectDataAbility StormBolt(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.StormBoltAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility FanOfKnives()
    {
        ObjectDataAbility ability = new();
        ability.FanOfKnivesAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Summon(ET.OpenWC3.Game.War3ObjectData objects, string baseCode)
    {
        ObjectDataAbility ability = new(objects);
        ability.SummonAbilityMarker = true;
        ability.SummonBaseCode = baseCode;
        return ability;
    }
    public static ObjectDataAbility Blizzard(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.BlizzardAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Channel()
    {
        ObjectDataAbility ability = new();
        ability.ChannelAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility AlternateForm(ET.OpenWC3.Game.War3ObjectData objects, string baseCode, bool morphAnimation)
    {
        ObjectDataAbility ability = new(objects);
        ability.AlternateFormAbilityMarker = true;
        ability.AlternateFormBaseCode = baseCode;
        ability.AlternateFormReverseScanRemaining = 5d;
        ability.AlternateFormUndeadScanRemaining = 1f;
        ability.AlternateFormCorporealScanRemaining = 1f;
        if (morphAnimation) ability.OverrideCastAnimation("Morph", Array.Empty<string>());
        return ability;
    }
    public static ObjectDataAbility RoboGoblin(ET.OpenWC3.Game.War3ObjectData objects, string baseCode)
    {
        ObjectDataAbility ability = AlternateForm(objects, baseCode, false);
        ability.RoboGoblinAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Militia(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.MilitiaAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility CallToArms()
    {
        ObjectDataAbility ability = new();
        ability.CallToArmsAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Root(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability._isPassiveOverride = false;
        ability.RootAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Monsoon(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability.MonsoonAbilityMarker = true;
        ability.MonsoonRecipients.Clear();
        ability.MonsoonSeen.Clear();
        ability.MonsoonLightningEffects = Array.Empty<string>();
        return ability;
    }
    public static ObjectDataAbility MonsoonDrain(ObjectDataAbility monsoon, bool building, float initial)
    {
        return MonsoonDrain(monsoon, monsoon.Owner, building, initial,
            ET.OpenWC3.Game.MonsoonAbilitySystem.Damage(monsoon), ET.OpenWC3.Game.MonsoonAbilitySystem.BuildingDamageFactor(monsoon));
    }
    public static ObjectDataAbility MonsoonDrain(ObjectDataAbility monsoon, UnitLegacy source,
        bool building, float initial, float damage, float buildingFactor)
    {
        ObjectDataAbility ability = new();
        ability.MonsoonDrainAbilityMarker = true;
        ability.MonsoonDrainMonsoon = monsoon;
        ability.MonsoonDrainSource = source;
        ability.MonsoonDrainInitial = initial;
        ability.MonsoonDrainDamage = building
            ? ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(damage, buildingFactor)
            : damage;
        return ability;
    }
    public static ObjectDataAbility StarfallDrain(ET.OpenWC3.Game.MonsoonPayload payload, bool building, float initial)
    {
        ObjectDataAbility ability = MonsoonDrain(payload.Monsoon, payload.Source,
            building, initial, payload.Damage, payload.BuildingFactor);
        ability.StarfallDrainAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Evasion()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "evasion";
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability._isPassiveOverride = true;
        ability.EvasionAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility VampiricOrb()
    {
        ObjectDataAbility ability = new();
        ability._isPassiveOverride = true;
        ability.VampiricOrbAbilityMarker = true;
        ability.VampiricOrbAmount = 0.5f;
        return ability;
    }
    public static ObjectDataAbility Blink()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "blink";
        ability.Cooldown = 10f;
        ability.ManaCost = 50f;
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.BlinkAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Berserk()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "berserk";
        ability.Learnable = true;
        ability.MaxLevel = 2;
        ability.Level = 0;
        ability.Prereq = candidate => candidate is ObjectDataAbility critical
            && CriticalStrikeSystem.MatchesAbility(critical);
        ability.PrereqLevel = 2;
        ability.BerserkAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Charm()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "charm";
        ability.Cooldown = 45f;
        ability.ManaCost = 125f;
        ability.CastRange = 700f;
        ability.Learnable = true;
        ability.Ultimate = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.CharmAbilityMarker = true;
        ability.CharmMaximumCreepLevel = 5;
        return ability;
    }
    public static ObjectDataAbility HolyLight()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "holybolt";
        ability.Cooldown = 5f;
        ability.ManaCost = 65f;
        ability.CastRange = 800f;
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.HolyLightAbilityMarker = true;
        ability.HolyLightHealAmount = 200f;
        return ability;
    }
    public static ObjectDataAbility ChainLightning()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "chainlightning";
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.ChainLightningAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility CriticalStrike()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "criticalstrike";
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.CriticalStrikeAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Silence()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "silence";
        ability.Cooldown = 15f;
        ability.ManaCost = 90f;
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.SilenceAbilityMarker = true;
        ability.SilenceAreaOfEffect = 200f;
        ability.SilenceDurationValue = 8f;
        return ability;
    }
    public static ObjectDataAbility Bloodlust()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "bloodlust";
        ability.Cooldown = 6f;
        ability.ManaCost = 50f;
        ability.CastRange = 600f;
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.BloodlustAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility WhirlWind()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "whirlwind";
        ability.Cooldown = 240f;
        ability.ManaCost = 250f;
        ability.Learnable = true;
        ability.Ultimate = true;
        ability.MaxLevel = 1;
        ability.Level = 0;
        ability.WhirlWindAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Immolation()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "immolation";
        ability.Cooldown = 0;
        ability.ManaCost = 0;
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.ImmolationAbilityMarker = true;
        ability.ImmolationDamagePerInterval = 35f;
        ability.ImmolationManaDrainedPerSecond = 5f;
        ability.ImmolationAreaOfEffect = 160f;
        return ability;
    }
    public static ObjectDataAbility Avatar()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "avatar";
        ability.Cooldown = 180f;
        ability.ManaCost = 150f;
        ability.Learnable = true;
        ability.Ultimate = true;
        ability.MaxLevel = 1;
        ability.Level = 0;
        ability.AvatarAbilityMarker = true;
        ability.AvatarBuffDuration = 60f;
        ability.AvatarDamageBonus = 20f;
        ability.AvatarArmorBonus = 5f;
        ability.AvatarHitPointBonus = 500f;
        return ability;
    }
    public static ObjectDataAbility Avatar(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = Avatar();
        ability.AvatarBuffObjectData = objects.GetBuff("BHav");
        ability.AvatarUseMagicImmunityCleanup = true;
        return ability;
    }
    public static ObjectDataAbility FarSight()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "farsight";
        ability.Learnable = true;
        ability.MaxLevel = 3;
        ability.Level = 0;
        ability.FarSightAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility FingerOfDeath()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "fingerofdeath";
        ability.Learnable = true;
        ability.MaxLevel = 1;
        ability.Level = 0;
        ability.FingerOfDeathAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility SoulPreservation()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "soulpreservation";
        ability.Learnable = true;
        ability.MaxLevel = 1;
        ability.Level = 0;
        ability.SoulPreservationAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility SoulPreservation(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = SoulPreservation();
        ability.SoulPreservationBuffData = objects.GetBuff("BNsl");
        ability.SoulPreservationUseMagicImmunityCleanup = true;
        return ability;
    }
    public static ObjectDataAbility DarkConversion()
    {
        ObjectDataAbility ability = new();
        ability.OrderId = "darkconversion";
        ability.Learnable = true;
        ability.MaxLevel = 1;
        ability.Level = 0;
        ability.DarkConversionAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility GoldMine()
    {
        ObjectDataAbility ability = new();
        ability._isPassiveOverride = true;
        ability.GoldMineAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility PossessedGoldMine()
    {
        ObjectDataAbility ability = GoldMine();
        ability.GoldMinePossessedMarker = true;
        return ability;
    }
    public static ObjectDataAbility SleepAlways()
    {
        ObjectDataAbility ability = new();
        ability.SleepAlwaysAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility CreepSleep()
    {
        ObjectDataAbility ability = SleepAlways();
        ability.CreepSleepAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Rally()
    {
        ObjectDataAbility ability = new();
        ability._isPassiveOverride = true;
        ability.RallyAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Warp()
    {
        ObjectDataAbility ability = new();
        ability.WarpAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Hero(PrimaryAttr primary, HeroStat str, HeroStat agi, HeroStat @int)
    {
        ObjectDataAbility ability = new();
        ability.HeroAbilityMarker = true;
        ability.Primary = primary;
        ability.Str = str;
        ability.Agi = agi;
        ability.Int = @int;
        return ability;
    }
    public static ObjectDataAbility Attack()
    {
        ObjectDataAbility ability = new();
        ability.AttackAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Move()
    {
        ObjectDataAbility ability = new();
        ability.MoveAbilityMarker = true;
        return ability;
    }
    public static ObjectDataAbility Repair()
    {
        ObjectDataAbility ability = new();
        ability.AutoCastPreemptsOrders = false;
        return ability;
    }
    public static ObjectDataAbility PocketFactoryProduction(ET.OpenWC3.Game.War3ObjectData objects,
        string unitId, float interval, float duration, float leashRange)
    {
        ObjectDataAbility ability = new(objects);
        ability.PocketFactoryProductionMarker = true;
        ability.PocketFactoryUnitId = unitId;
        ability.PocketFactoryIntervalTicks = Math.Max(1,(int)MathF.Ceiling(interval/World.TickSeconds));
        ability.PocketFactorySpawnDuration = duration;
        ability.PocketFactoryLeashRange = leashRange;
        ability.PocketFactoryProducedCount = 0;
        return ability;
    }
    public static ObjectDataAbility ItemIllusion(ET.OpenWC3.Game.War3ObjectData objects)
    {
        ObjectDataAbility ability = new(objects);
        ability._incomingDamagePriority = 3;
        return ability;
    }
    public static ObjectDataAbility TranquilityRegen(float rate = 0)
    {
        ObjectDataAbility ability = new();
        ability._isPassiveOverride = true;
        ability.TranquilityRegenMarker = true;
        ability.TranquilityRegenRate = rate;
        return ability;
    }
    internal void SpawnWaveSpecialArt(string art, UnitLegacy unit)=>
        SpawnAttachedArt(art,unit,SpecialAttachments,ObjectDataArtLifeSpan);
    internal void SpawnCleaveSpecialArt(string art, UnitLegacy unit, float lifeSpan)=>
        SpawnAttachedArt(art,unit,SpecialAttachments,lifeSpan);
    internal void SpawnItemRestoreTargetArt(string art, UnitLegacy unit)=>
        SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);
    internal void SpawnFeedbackAttackArt(string art, UnitLegacy target)=>
        SpawnAttachedArt(art,target,SpecialAttachments,1.2f);
    public ET.OpenWC3.Game.War3TypeData GetObjectTypeData(string typeId)=>ObjectsSource.Get(typeId);




    internal void NotifyInventoryChanged()
    {
        string code=(ObjectData.GetString("code",ObjectData.BaseId)??Rawcode)?.Trim();
        if(string.Equals(code,"AInv",StringComparison.OrdinalIgnoreCase))
            Owner?.World?.Publish(new War3InventoryAbilityChanged { Unit = Owner });
    }


    public bool PersistsIntrinsicMorph
    {
        get
        {
            // CAbilityBaseSell +f0 (3fc760) returns 1 for static/dynamic sellers.
            string code=ObjectData.GetString("code",ObjectData.BaseId)?.Trim();
            if(string.IsNullOrEmpty(code))code=Rawcode;
            return code.Equals("Asei",StringComparison.OrdinalIgnoreCase)
                ||code.Equals("Asid",StringComparison.OrdinalIgnoreCase)
                ||code.Equals("Asel",StringComparison.OrdinalIgnoreCase)
                ||code.Equals("Asud",StringComparison.OrdinalIgnoreCase);
        }
    }
}
