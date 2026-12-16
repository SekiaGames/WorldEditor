using System;
using System.Collections.Generic;
namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;
using ET.OpenWC3.Pathing;
using ET.OpenWC3.Game;

[EnableClass]
public partial class COrder
{
    internal COrderState _state = new();

    public int FieldC { get => _state.FieldC; set => _state.FieldC = value; }
    public int Field10 { get => _state.Field10; set => _state.Field10 = value; }
    public int ReferenceCount4 { get => _state.ReferenceCount4; set => _state.ReferenceCount4 = value; }
    public int RefCount { get => _state.RefCount; set => _state.RefCount = value; }
    public int Field20 { get => _state.Field20; set => _state.Field20 = value; }
    public int Field28 { get => _state.Field28; set => _state.Field28 = value; }
    public int Flags20 { get => Field20; set => Field20 = value; }
    public NativeListHead NextOrder2c { get => _state.NextOrder2c; set => _state.NextOrder2c = value; }
    public NativeListHead List38 { get => _state.List38; set => _state.List38 = value; }
    public int Field24 { get => _state.Field24; set => _state.Field24 = value; }
    public COrderSpecialKind SpecialKind { get => _state.SpecialKind; set => _state.SpecialKind = value; }
    public float RootAngle { get => _state.RootAngle; set => _state.RootAngle = value; }
    internal MovementExecution LocustMove { get => _state.LocustMove; set => _state.LocustMove = value; }
    internal Vec2 LocustPoint { get => _state.LocustPoint; set => _state.LocustPoint = value; }
    internal UnitLegacy LocustOwner { get => _state.LocustOwner; set => _state.LocustOwner = value; }
    internal Vec2 LocustCasterPos { get => _state.LocustCasterPos; set => _state.LocustCasterPos = value; }
    internal float LocustTetherArea { get => _state.LocustTetherArea; set => _state.LocustTetherArea = value; }
    internal UnitLegacy LocustTarget { get => _state.LocustTarget; set => _state.LocustTarget = value; }
    internal UnitLegacy LocustCaster { get => _state.LocustCaster; set => _state.LocustCaster = value; }
    internal JassGameNatives ItemOwner => _state.ItemOwnerRef.Entity;
    internal EntityRef<JassGameNatives> ItemOwnerRef { get => _state.ItemOwnerRef; set => _state.ItemOwnerRef = value; }
    internal EntityRef<JassGameNatives.ItemRef> ItemRef { get => _state.ItemRef; set => _state.ItemRef = value; }
    internal Func<UnitLegacy,JassGameNatives.ItemRef,bool> ItemCanPick { get => _state.ItemCanPick; set => _state.ItemCanPick = value; }
    internal Action<UnitLegacy,JassGameNatives.ItemRef> ItemAddItem { get => _state.ItemAddItem; set => _state.ItemAddItem = value; }
    internal bool ItemHasPickFields { get => _state.ItemHasPickFields; set => _state.ItemHasPickFields = value; }
    internal Func<UnitLegacy,JassGameNatives.ItemRef,Vec2,bool> ItemDrop { get => _state.ItemDrop; set => _state.ItemDrop = value; }
    internal Vec2 ItemDestination { get => _state.ItemDestination; set => _state.ItemDestination = value; }
    internal bool ItemPawn { get => _state.ItemPawn; set => _state.ItemPawn = value; }
    internal UnitLegacy ItemDeliveryTarget { get => _state.ItemDeliveryTarget; set => _state.ItemDeliveryTarget = value; }
    internal MovementExecution ItemMove { get => _state.ItemMove; set => _state.ItemMove = value; }
    internal MovementExecution MilitiaMove { get => _state.MilitiaMove; set => _state.MilitiaMove = value; }
    internal CPathingFootprint? MilitiaFootprint { get => _state.MilitiaFootprint; set => _state.MilitiaFootprint = value; }
    internal ObjectDataAbility MilitiaAbility { get => _state.MilitiaAbility; set => _state.MilitiaAbility = value; }
    internal UnitLegacy MilitiaHall { get => _state.MilitiaHall; set => _state.MilitiaHall = value; }
    internal bool MilitiaToMilitia { get => _state.MilitiaToMilitia; set => _state.MilitiaToMilitia = value; }
    internal Vec2 InjuryDestination { get => _state.InjuryDestination; set => _state.InjuryDestination = value; }
    internal COrder InjuryResume { get => _state.InjuryResume; set => _state.InjuryResume = value; }
    internal UnitLegacy InjuryThreat { get => _state.InjuryThreat; set => _state.InjuryThreat = value; }
    internal MovementExecution InjuryMove { get => _state.InjuryMove; set => _state.InjuryMove = value; }
    public Vec2 ConstructionPoint { get => _state.ConstructionPoint; set => _state.ConstructionPoint = value; }
    public UnitLegacy ConstructionStructure { get => _state.ConstructionStructure; set => _state.ConstructionStructure = value; }
    internal MovementExecution ConstructionMove { get => _state.ConstructionMove; set => _state.ConstructionMove = value; }
    internal Func<UnitLegacy,Vec2,COrder> ConstructionBegin { get => _state.ConstructionBegin; set => _state.ConstructionBegin = value; }
    internal Action<UnitLegacy> ConstructionRefund { get => _state.ConstructionRefund; set => _state.ConstructionRefund = value; }
    internal float ConstructionCompletionRadius { get => _state.ConstructionCompletionRadius; set => _state.ConstructionCompletionRadius = value; }
    internal CPathingFootprint? ConstructionPathingTarget { get => _state.ConstructionPathingTarget; set => _state.ConstructionPathingTarget = value; }
    internal bool ConstructionStarted { get => _state.ConstructionStarted; set => _state.ConstructionStarted = value; }
    internal bool ConstructionFoundationCreated { get => _state.ConstructionFoundationCreated; set => _state.ConstructionFoundationCreated = value; }
    internal bool ConstructionRefunded { get => _state.ConstructionRefunded; set => _state.ConstructionRefunded = value; }
    internal bool ConstructionBeginningFoundation { get => _state.ConstructionBeginningFoundation; set => _state.ConstructionBeginningFoundation = value; }
    internal Func<UnitLegacy,bool> ConstructionFoundationReady { get => _state.ConstructionFoundationReady; set => _state.ConstructionFoundationReady = value; }
    internal int ConstructionClearanceTicks { get => _state.ConstructionClearanceTicks; set => _state.ConstructionClearanceTicks = value; }
    internal float? ConstructionContactRadius { get => _state.ConstructionContactRadius; set => _state.ConstructionContactRadius = value; }
    internal int ConstructionDirectPushCooldown { get => _state.ConstructionDirectPushCooldown; set => _state.ConstructionDirectPushCooldown = value; }
    internal int ConstructionStalledTicks { get => _state.ConstructionStalledTicks; set => _state.ConstructionStalledTicks = value; }
    internal float ConstructionBestDistance { get => _state.ConstructionBestDistance; set => _state.ConstructionBestDistance = value; }
    internal float ConstructionRemaining { get => _state.ConstructionRemaining; set => _state.ConstructionRemaining = value; }
    internal float ConstructionRange { get => _state.ConstructionRange; set => _state.ConstructionRange = value; }
    internal Func<UnitLegacy,CPathingFootprint?,bool> ConstructionContactReached { get => _state.ConstructionContactReached; set => _state.ConstructionContactReached = value; }
    internal int ConstructionApproachStallTicks { get => _state.ConstructionApproachStallTicks; set => _state.ConstructionApproachStallTicks = value; }
    internal bool ConstructionArrived { get => _state.ConstructionArrived; set => _state.ConstructionArrived = value; }
    public Ability CastAbility { get => _state.CastAbility; set => _state.CastAbility = value; }
    public bool CastAutomatic { get => _state.CastAutomatic; set => _state.CastAutomatic = value; }
    public UnitLegacy CastTarget
    {
        get => _state.CastTarget;
        set
        {
            if (ReferenceEquals(_state.CastTarget, value)) return;
            _state.CastTarget = value;
            NotifyTargetChanged();
        }
    }
    public object CastDestructableTarget { get => _state.CastDestructableTarget; set => _state.CastDestructableTarget = value; }
    public Vec2 CastPoint { get => _state.CastPoint; set => _state.CastPoint = value; }
    internal bool CastCheckedBeforeQueue { get => _state.CastCheckedBeforeQueue; set => _state.CastCheckedBeforeQueue = value; }
    internal bool CastStarted { get => _state.CastStarted; set => _state.CastStarted = value; }
    internal bool CastEffectCommitted { get => _state.CastEffectCommitted; set => _state.CastEffectCommitted = value; }
    internal bool CastWaitingForCastReady { get => _state.CastWaitingForCastReady; set => _state.CastWaitingForCastReady = value; }
    public float CastPointDuration { get => _state.CastPointDuration; internal set => _state.CastPointDuration = value; }
    public float CastPointRemaining { get => _state.CastPointRemaining; internal set => _state.CastPointRemaining = value; }
    internal float CastBackswingRemaining { get => _state.CastBackswingRemaining; set => _state.CastBackswingRemaining = value; }
    internal bool CastBecameChanneling { get => _state.CastBecameChanneling; set => _state.CastBecameChanneling = value; }
    public bool CastAnimationPlaybackRequested { get => _state.CastAnimationPlaybackRequested; internal set => _state.CastAnimationPlaybackRequested = value; }
    internal MovementExecution CastApproachMove { get => _state.CastApproachMove; set => _state.CastApproachMove = value; }
    internal bool CastApproachStarted { get => _state.CastApproachStarted; set => _state.CastApproachStarted = value; }
    public bool IsInCastPoint => SpecialKind == COrderSpecialKind.Cast && CastStarted && !CastWaitingForCastReady && !CastEffectCommitted;
    public bool IsInBackswing => SpecialKind == COrderSpecialKind.Cast && CastEffectCommitted && CastAbility?.IsChanneling != true
        && CastBackswingRemaining > 0f;
    public string CastAnimationPrimaryTag => CastAbility?.CastAnimationPrimaryTag ?? "Spell";
    public IReadOnlyList<string> CastAnimationSecondaryTags => CastAbility?.CastAnimationSecondaryTags ?? Array.Empty<string>();
    public int CastAnimationPhase => CastAbility?.IsChanneling == true ? 2 : IsInBackswing && CastBecameChanneling ? 3 : 1;
    public bool HasCastBegun => CastStarted;
    internal EntityRef<JassGameNatives> HarvestOwnerRef { get => _state.HarvestOwnerRef; set => _state.HarvestOwnerRef = value; }
    internal JassGameNatives HarvestOwner => _state.HarvestOwnerRef.Entity;
    internal UnitLegacy HarvestMine { get => _state.HarvestMine; set => _state.HarvestMine = value; }
    internal bool HarvestReturnGold { get => _state.HarvestReturnGold; set => _state.HarvestReturnGold = value; }
    internal int HarvestWorkerId { get => _state.HarvestWorkerId; set => _state.HarvestWorkerId = value; }
    internal bool HarvestGoldChannel { get => _state.HarvestGoldChannel; set => _state.HarvestGoldChannel = value; }
    internal bool HarvestAcolyteChannel { get => _state.HarvestAcolyteChannel; set => _state.HarvestAcolyteChannel = value; }
    internal bool HarvestWispGoldChannel { get => _state.HarvestWispGoldChannel; set => _state.HarvestWispGoldChannel = value; }
    internal bool HarvestWispLumberChannel { get => _state.HarvestWispLumberChannel; set => _state.HarvestWispLumberChannel = value; }
    internal int HarvestTreeId { get => _state.HarvestTreeId; set => _state.HarvestTreeId = value; }
    internal MovementExecution HarvestMove { get => _state.HarvestMove; set => _state.HarvestMove = value; }
    internal Vec2 HarvestGoal { get => _state.HarvestGoal; set => _state.HarvestGoal = value; }
    internal CPathingFootprint? HarvestMinePath { get => _state.HarvestMinePath; set => _state.HarvestMinePath = value; }
    internal float HarvestTimer { get => _state.HarvestTimer; set => _state.HarvestTimer = value; }
    internal PlayerHarvestOrderSystem.Phase HarvestPhase { get => _state.HarvestPhase; set => _state.HarvestPhase = value; }
    internal bool HarvestReturnOnly { get => _state.HarvestReturnOnly; set => _state.HarvestReturnOnly = value; }
    internal UnitLegacy HarvestReturnReceiver { get => _state.HarvestReturnReceiver; set => _state.HarvestReturnReceiver = value; }
    internal bool HarvestInsideMine { get => _state.HarvestInsideMine; set => _state.HarvestInsideMine = value; }
    internal bool HarvestJoinedChannel { get => _state.HarvestJoinedChannel; set => _state.HarvestJoinedChannel = value; }
    internal int HarvestChannelSlot { get => _state.HarvestChannelSlot; set => _state.HarvestChannelSlot = value; }
    internal bool HarvestWispTreeClaim { get => _state.HarvestWispTreeClaim; set => _state.HarvestWispTreeClaim = value; }
    internal bool HarvestMountedTree { get => _state.HarvestMountedTree; set => _state.HarvestMountedTree = value; }
    internal Vec2 HarvestWispDismountPosition { get => _state.HarvestWispDismountPosition; set => _state.HarvestWispDismountPosition = value; }
    internal EntityRef<War3SpecialEffect> HarvestWispTreeEffect { get => _state.HarvestWispTreeEffect; set => _state.HarvestWispTreeEffect = value; }
    internal bool HarvestWispPathingWasEnabled { get => _state.HarvestWispPathingWasEnabled; set => _state.HarvestWispPathingWasEnabled = value; }
    internal int HarvestArrivalRetries { get => _state.HarvestArrivalRetries; set => _state.HarvestArrivalRetries = value; }
    internal int HarvestApproachTicks { get => _state.HarvestApproachTicks; set => _state.HarvestApproachTicks = value; }
    internal bool HarvestCollisionDisabled { get => _state.HarvestCollisionDisabled; set => _state.HarvestCollisionDisabled = value; }
    internal bool HarvestStartApplied { get => _state.HarvestStartApplied; set => _state.HarvestStartApplied = value; }
    internal CPathingFootprint? HarvestHomePath { get => _state.HarvestHomePath; set => _state.HarvestHomePath = value; }
    internal Vec2 HarvestHomeTarget { get => _state.HarvestHomeTarget; set => _state.HarvestHomeTarget = value; }
    internal int HarvestHomeTicks { get => _state.HarvestHomeTicks; set => _state.HarvestHomeTicks = value; }
    internal int HarvestHomeRetries { get => _state.HarvestHomeRetries; set => _state.HarvestHomeRetries = value; }
    internal Vec2 HarvestHomeGoal { get => _state.HarvestHomeGoal; set => _state.HarvestHomeGoal = value; }
    internal bool HarvestHomeGoalValid { get => _state.HarvestHomeGoalValid; set => _state.HarvestHomeGoalValid = value; }
    internal Vec2 HarvestLastPos { get => _state.HarvestLastPos; set => _state.HarvestLastPos = value; }
    internal int HarvestStuckTicks { get => _state.HarvestStuckTicks; set => _state.HarvestStuckTicks = value; }
    internal bool HarvestWasHidden { get => _state.HarvestWasHidden; set => _state.HarvestWasHidden = value; }
    internal bool HarvestWasInvulnerable { get => _state.HarvestWasInvulnerable; set => _state.HarvestWasInvulnerable = value; }
    internal bool HarvestWasUntargetable { get => _state.HarvestWasUntargetable; set => _state.HarvestWasUntargetable = value; }
    internal bool HarvestPathingWasEnabled { get => _state.HarvestPathingWasEnabled; set => _state.HarvestPathingWasEnabled = value; }
    internal int HarvestWorkAnimationVersion { get => _state.HarvestWorkAnimationVersion; set => _state.HarvestWorkAnimationVersion = value; }
    internal bool HarvestIsGold => HarvestReturnOnly ? HarvestReturnGold : HarvestMine != null;
    internal string HarvestWorkAnimation => HarvestPhase == PlayerHarvestOrderSystem.Phase.Harvesting && HarvestGoldChannel ? "Stand"
        : HarvestPhase == PlayerHarvestOrderSystem.Phase.Harvesting && !HarvestWispLumberChannel && !HarvestGoldChannel ? "Attack"
        : null;
    internal int HarvestWorkAnimationRestartVersion => HarvestWorkAnimationVersion;
    internal string HarvestWorkAnimationFollowup => HarvestWorkAnimation == "Attack" ? "Stand" : null;
    internal IReadOnlyCollection<string> HarvestWorkAnimationSecondaryTags =>
        HarvestPhase == PlayerHarvestOrderSystem.Phase.Harvesting && HarvestAcolyteChannel
            ? PlayerHarvestOrderSystem.AcolyteGoldAnimationTags
            : Array.Empty<string>();
    internal bool HarvestIsWispMounted => HarvestWispLumberChannel && HarvestMountedTree && HarvestPhase == PlayerHarvestOrderSystem.Phase.Harvesting;
    internal bool HarvestIsReturning => HarvestPhase == PlayerHarvestOrderSystem.Phase.ToHome;
    internal EntityRef<JassGameNatives> RepairOwnerRef { get => _state.RepairOwnerRef; set => _state.RepairOwnerRef = value; }
    internal JassGameNatives RepairOwner => _state.RepairOwnerRef.Entity;
    internal UnitLegacy RepairStructure { get => _state.RepairStructure; set => _state.RepairStructure = value; }
    internal float RepairLifePerSecond { get => _state.RepairLifePerSecond; set => _state.RepairLifePerSecond = value; }
    internal float RepairTotalGold { get => _state.RepairTotalGold; set => _state.RepairTotalGold = value; }
    internal float RepairTotalLumber { get => _state.RepairTotalLumber; set => _state.RepairTotalLumber = value; }
    internal CPathingFootprint? RepairPathingTarget { get => _state.RepairPathingTarget; set => _state.RepairPathingTarget = value; }
    internal MovementExecution RepairMove { get => _state.RepairMove; set => _state.RepairMove = value; }
    internal float RepairGoldAccumulator { get => _state.RepairGoldAccumulator; set => _state.RepairGoldAccumulator = value; }
    internal float RepairLumberAccumulator { get => _state.RepairLumberAccumulator; set => _state.RepairLumberAccumulator = value; }
    internal bool RepairArrived { get => _state.RepairArrived; set => _state.RepairArrived = value; }
    internal ObjectDataAbility RepairAbility { get => _state.RepairAbility; set => _state.RepairAbility = value; }
    internal Vec2 RepairApproachTarget { get => _state.RepairApproachTarget; set => _state.RepairApproachTarget = value; }
    internal float RepairApproachFacing { get => _state.RepairApproachFacing; set => _state.RepairApproachFacing = value; }
    internal float RepairApproachExtent { get => _state.RepairApproachExtent; set => _state.RepairApproachExtent = value; }
    internal float RepairApproachRange { get => _state.RepairApproachRange; set => _state.RepairApproachRange = value; }
    internal int RepairApproachOverlay { get => _state.RepairApproachOverlay; set => _state.RepairApproachOverlay = value; }
    internal Vec2 RepairMovementTarget => RepairMove.IsValid ? RepairMove.MovementTarget : RepairStructure.Pos;

    public COrder() { }
    public COrder(int command, int source = 0) =>
        ET.StandalonePathing.Orders.NativeOrderConstruction.Configure(this, command, source);
}
