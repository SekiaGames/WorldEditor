﻿using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class UnitLegacy
{
    // One typed mapping serves full type replacement and object-field deltas.
    // previous == null requests full replacement; live instance modifiers stay outside it.
    internal void ApplyTypeIdentityFields(UnitLegacy previous, UnitLegacy template)
    {
        if (previous == null || TypeFieldChanged(previous.Name, template.Name)) Name = template.Name;
        if (previous == null || TypeFieldChanged(previous.TypeId, template.TypeId)) TypeId = template.TypeId;
        if (previous == null) World?.BumpUnitVersion();
        if (previous == null || TypeFieldChanged(previous.SkinTypeId, template.SkinTypeId)) SkinTypeId = template.SkinTypeId;
        if (previous == null || TypeFieldChanged(previous.Capabilities, template.Capabilities)) Capabilities = template.Capabilities;
        if (previous == null)
            Classifications = template.Classifications | (Classifications & (Classification.Summoned | Classification.Hero));
        if (previous == null || TypeFieldChanged(previous.RaceId, template.RaceId)) RaceId = template.RaceId;
        if (previous == null || TypeFieldChanged(previous.ObjectDataRace, template.ObjectDataRace)) ObjectDataRace = template.ObjectDataRace;
        if (previous == null || TypeFieldChanged(previous.IsCritter, template.IsCritter)) IsCritter = template.IsCritter;
        if (previous == null || TypeFieldChanged(previous.TargetType, template.TargetType)) TargetType = template.TargetType;
        if (previous == null || TypeFieldChanged(previous.TypeLevel, template.TypeLevel)) TypeLevel = template.TypeLevel;
        if (previous == null || TypeFieldChanged(previous.VertexColorRgba, template.VertexColorRgba)) VertexColorRgba = template.VertexColorRgba;
        if (previous == null || TypeFieldChanged(previous.TypeTeamColorIndex, template.TypeTeamColorIndex)) TypeTeamColorIndex = template.TypeTeamColorIndex;
        if (previous == null && !HasCustomTeamColor && TypeTeamColorIndex >= 0)
            TeamColorIndex = TypeTeamColorIndex;
    }

    internal void ApplyTypeCombatFields(UnitLegacy previous, UnitLegacy template)
    {
        if (previous == null || TypeFieldChanged(previous.MaxLifeBase, template.MaxLifeBase)) MaxLifeBase = template.MaxLifeBase;
        if (previous == null || TypeFieldChanged(previous.ArmorBase, template.ArmorBase)) ArmorBase = template.ArmorBase;
        if (previous == null || TypeFieldChanged(previous.MoveSpeedBase, template.MoveSpeedBase)) MoveSpeedBase = template.MoveSpeedBase;
        if (previous == null || TypeFieldChanged(previous.Stats.MoveSpeedMinimum, template.Stats.MoveSpeedMinimum)) Stats.MoveSpeedMinimum = template.Stats.MoveSpeedMinimum;
        if (previous == null || TypeFieldChanged(previous.Stats.MoveSpeedMaximum, template.Stats.MoveSpeedMaximum)) Stats.MoveSpeedMaximum = template.Stats.MoveSpeedMaximum;
        if (previous == null || TypeFieldChanged(previous.Stats.MovementSpeedBuildingType, template.Stats.MovementSpeedBuildingType)) Stats.MovementSpeedBuildingType = template.Stats.MovementSpeedBuildingType;
        if (previous == null || TypeFieldChanged(previous.AttackDamageBase, template.AttackDamageBase)) AttackDamageBase = template.AttackDamageBase;
        if (previous == null || TypeFieldChanged(previous.AttackRange, template.AttackRange)) AttackRange = template.AttackRange;
        if (previous == null || TypeFieldChanged(previous.BaseAttackTime, template.BaseAttackTime)) BaseAttackTime = template.BaseAttackTime;
        if (previous == null || TypeFieldChanged(previous.DamagePoint, template.DamagePoint)) DamagePoint = template.DamagePoint;
        if (previous == null || TypeFieldChanged(previous.Backswing, template.Backswing)) Backswing = template.Backswing;
        if (previous == null || TypeFieldChanged(previous.CastPointSeconds, template.CastPointSeconds)) CastPointSeconds = template.CastPointSeconds;
        if (previous == null || TypeFieldChanged(previous.CastBackswingSeconds, template.CastBackswingSeconds)) CastBackswingSeconds = template.CastBackswingSeconds;
        if (previous == null || TypeFieldChanged(previous.AttackType, template.AttackType)) AttackType = template.AttackType;
        if (previous == null || TypeFieldChanged(previous.DefenseType, template.DefenseType)) DefenseType = template.DefenseType;
    }

    internal void ApplyTypeSpatialFields(UnitLegacy previous, UnitLegacy template)
    {
        if (previous == null || TypeFieldChanged(previous.CollisionSize, template.CollisionSize)) CollisionSize = template.CollisionSize;
        if (previous == null || TypeFieldChanged(previous.MovementType, template.MovementType)) MovementType = template.MovementType;
        if (previous == null || TypeFieldChanged(previous.FlyHeight, template.FlyHeight)) FlyHeight = template.FlyHeight;
        if (previous == null || TypeFieldChanged(previous.IsBuilding, template.IsBuilding)) IsBuilding = template.IsBuilding;
        if (previous == null || TypeFieldChanged(previous.TargetPriority, template.TargetPriority)) TargetPriority = template.TargetPriority;
        if (previous == null || TypeFieldChanged(previous.SelectionPriority, template.SelectionPriority)) SelectionPriority = template.SelectionPriority;
        if (previous == null || TypeFieldChanged(previous.XpBounty, template.XpBounty)) XpBounty = template.XpBounty;
        if (previous == null || TypeFieldChanged(previous.GoldBountyBase, template.GoldBountyBase)) GoldBountyBase = template.GoldBountyBase;
        if (previous == null || TypeFieldChanged(previous.GoldBountyDice, template.GoldBountyDice)) GoldBountyDice = template.GoldBountyDice;
        if (previous == null || TypeFieldChanged(previous.GoldBountySides, template.GoldBountySides)) GoldBountySides = template.GoldBountySides;
        if (previous == null || TypeFieldChanged(previous.LumberBountyBase, template.LumberBountyBase)) LumberBountyBase = template.LumberBountyBase;
        if (previous == null || TypeFieldChanged(previous.LumberBountyDice, template.LumberBountyDice)) LumberBountyDice = template.LumberBountyDice;
        if (previous == null || TypeFieldChanged(previous.LumberBountySides, template.LumberBountySides)) LumberBountySides = template.LumberBountySides;
        if (previous == null || TypeFieldChanged(previous.FormationRank, template.FormationRank)) FormationRank = template.FormationRank;
        if (previous == null || TypeFieldChanged(previous.RepulseEnabled, template.RepulseEnabled)) RepulseEnabled = template.RepulseEnabled;
        if (previous == null || TypeFieldChanged(previous.RepulseParameter, template.RepulseParameter)) RepulseParameter = template.RepulseParameter;
        if (previous == null || TypeFieldChanged(previous.RepulseGroup, template.RepulseGroup)) RepulseGroup = template.RepulseGroup;
        if (previous == null || TypeFieldChanged(previous.RepulsePriority, template.RepulsePriority)) RepulsePriority = template.RepulsePriority;
        if (previous == null || TypeFieldChanged(previous.Stats.SightRadius, template.Stats.SightRadius)) Stats.SightRadius = template.Stats.SightRadius;
        if (previous == null || TypeFieldChanged(previous.Stats.SightRadiusNight, template.Stats.SightRadiusNight)) Stats.SightRadiusNight = template.Stats.SightRadiusNight;
    }

    internal void ApplyTypeVitalsFields(UnitLegacy previous, UnitLegacy template)
    {
        if (previous == null || TypeFieldChanged(previous.MaxManaBase, template.MaxManaBase)) MaxManaBase = template.MaxManaBase;
        if (previous == null || TypeFieldChanged(previous.Health.InitialMana, template.Health.InitialMana)) Health.InitialMana = template.Health.InitialMana;
        if (previous == null || TypeFieldChanged(previous.LifeRegen, template.LifeRegen)) LifeRegen = template.LifeRegen;
        if (previous == null || TypeFieldChanged(previous.DefaultLifeRegen, template.DefaultLifeRegen)) DefaultLifeRegen = template.DefaultLifeRegen;
        if (previous == null || TypeFieldChanged(previous.ManaRegen, template.ManaRegen)) ManaRegen = template.ManaRegen;
        if (previous == null || TypeFieldChanged(previous.LifeRegenType, template.LifeRegenType)) LifeRegenType = template.LifeRegenType;
    }

    internal void ApplyTypeBehaviorFields(UnitLegacy previous, UnitLegacy template)
    {
        if (previous == null || TypeFieldChanged(previous.TurnRate, template.TurnRate)) TurnRate = template.TurnRate;
        if (previous == null || TypeFieldChanged(previous.DefaultTurnSpeed, template.DefaultTurnSpeed)) DefaultTurnSpeed = template.DefaultTurnSpeed;
        if (previous == null || TypeFieldChanged(previous.DefaultAcquisitionRange, template.DefaultAcquisitionRange)) DefaultAcquisitionRange = template.DefaultAcquisitionRange;
        if (previous == null || TypeFieldChanged(previous.OrientInterp, template.OrientInterp)) OrientInterp = template.OrientInterp;
        if (previous == null || TypeFieldChanged(previous.DefaultFacingWindow, template.DefaultFacingWindow)) DefaultFacingWindow = template.DefaultFacingWindow;
        if (previous == null || TypeFieldChanged(previous.FacingWindow, template.FacingWindow)) FacingWindow = template.FacingWindow;
        if (previous == null || TypeFieldChanged(previous.AcquisitionRange, template.AcquisitionRange)) AcquisitionRange = template.AcquisitionRange;
        if (previous == null || TypeFieldChanged(previous.CanFlee, template.CanFlee)) CanFlee = template.CanFlee;
        if (previous == null || TypeFieldChanged(previous.PathingTexturePath, template.PathingTexturePath)) PathingTexturePath = template.PathingTexturePath;
        if (previous == null || TypeFieldChanged(previous.ProjectileLaunchZ, template.ProjectileLaunchZ)) ProjectileLaunchZ = template.ProjectileLaunchZ;
        if (previous == null || TypeFieldChanged(previous.ProjectileImpactZ, template.ProjectileImpactZ)) ProjectileImpactZ = template.ProjectileImpactZ;
        if (previous == null || TypeFieldChanged(previous.DeathAnimTime, template.DeathAnimTime)) DeathAnimTime = template.DeathAnimTime;
        if (previous == null || TypeFieldChanged(previous.Decays, template.Decays)) Decays = template.Decays;
    }

    static bool TypeFieldChanged<T>(T previous, T template) =>
        !EqualityComparer<T>.Default.Equals(previous, template);
}
