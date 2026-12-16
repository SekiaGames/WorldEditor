﻿﻿﻿using System;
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
