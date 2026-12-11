using System.Collections.Generic;
namespace ET.OpenWC3;


[EnableClass]
public sealed partial class Weapon
{
    // Preserve instance/technology modifiers; apply only fields changed in object data.
    internal void ApplyTypeTemplateDelta(Weapon previous, Weapon template)
    {
        if (previous == null || previous.NativeWeaponType != template.NativeWeaponType)
            _nativeWeaponType = template._nativeWeaponType;
        if (previous == null || TemplateFieldChanged(previous.Enabled, template.Enabled)) Enabled = template.Enabled;
        if (previous == null || TemplateFieldChanged(previous.ShowUI, template.ShowUI)) ShowUI = template.ShowUI;
        if (previous == null || TemplateFieldChanged(previous.RootDisabled, template.RootDisabled)) RootDisabled = template.RootDisabled;
        if (previous == null || TemplateFieldChanged(previous.Name, template.Name)) Name = template.Name;
        if (previous == null || TemplateFieldChanged(previous.AttackType, template.AttackType)) AttackType = template.AttackType;
        if (previous == null || TemplateFieldChanged(previous.WeaponType, template.WeaponType)) WeaponType = template.WeaponType;
        if (previous == null || TemplateFieldChanged(previous.AttackDisableCategory, template.AttackDisableCategory)) AttackDisableCategory = template.AttackDisableCategory;
        if (previous == null || TemplateFieldChanged(previous.CanTargetTrees, template.CanTargetTrees)) CanTargetTrees = template.CanTargetTrees;
        if (previous == null || TemplateFieldChanged(previous.DamageBase, template.DamageBase)) DamageBase = template.DamageBase;
        if (previous == null || TemplateFieldChanged(previous.DamageDice, template.DamageDice)) DamageDice = template.DamageDice;
        if (previous == null || TemplateFieldChanged(previous.DamageSides, template.DamageSides)) DamageSides = template.DamageSides;
        if (previous == null || TemplateFieldChanged(previous.PercentDamageBonusExcluded, template.PercentDamageBonusExcluded)) PercentDamageBonusExcluded = template.PercentDamageBonusExcluded;
        if (previous == null || TemplateFieldChanged(previous.BaseCooldown, template.BaseCooldown)) BaseCooldown = template.BaseCooldown;
        if (previous == null || TemplateFieldChanged(previous.Range, template.Range)) Range = template.Range;
        if (previous == null || TemplateFieldChanged(previous.EnsnareRangeExcluded, template.EnsnareRangeExcluded)) EnsnareRangeExcluded = template.EnsnareRangeExcluded;
        if (previous == null || TemplateFieldChanged(previous.RangeMotionBuffer, template.RangeMotionBuffer)) RangeMotionBuffer = template.RangeMotionBuffer;
        if (previous == null || TemplateFieldChanged(previous.MinimumRange, template.MinimumRange)) MinimumRange = template.MinimumRange;
        if (previous == null || TemplateFieldChanged(previous.DamagePoint, template.DamagePoint)) DamagePoint = template.DamagePoint;
        if (previous == null || TemplateFieldChanged(previous.Backswing, template.Backswing)) Backswing = template.Backswing;
        if (previous == null || TemplateFieldChanged(previous.MissileHoming, template.MissileHoming)) MissileHoming = template.MissileHoming;
        if (previous == null || TemplateFieldChanged(previous.MissileSpeed, template.MissileSpeed)) MissileSpeed = template.MissileSpeed;
        if (previous == null || TemplateFieldChanged(previous.MissileArt, template.MissileArt)) MissileArt = template.MissileArt;
        if (previous == null || TemplateFieldChanged(previous.MissileLaunchX, template.MissileLaunchX)) MissileLaunchX = template.MissileLaunchX;
        if (previous == null || TemplateFieldChanged(previous.MissileLaunchY, template.MissileLaunchY)) MissileLaunchY = template.MissileLaunchY;
        if (previous == null || TemplateFieldChanged(previous.MissileLaunchZ, template.MissileLaunchZ)) MissileLaunchZ = template.MissileLaunchZ;
        if (previous == null || TemplateFieldChanged(previous.MissileImpactZ, template.MissileImpactZ)) MissileImpactZ = template.MissileImpactZ;
        if (previous == null || TemplateFieldChanged(previous.Targets, template.Targets)) Targets = template.Targets;
        if (previous == null || TemplateFieldChanged(previous.RequiredAnimationProperty, template.RequiredAnimationProperty)) RequiredAnimationProperty = template.RequiredAnimationProperty;
        if (previous == null || TemplateFieldChanged(previous.ForbiddenAnimationProperty, template.ForbiddenAnimationProperty)) ForbiddenAnimationProperty = template.ForbiddenAnimationProperty;
        if (previous == null || TemplateFieldChanged(previous.Kind, template.Kind)) Kind = template.Kind;
        if (previous == null || TemplateFieldChanged(previous.SplashFactor, template.SplashFactor)) SplashFactor = template.SplashFactor;
        if (previous == null || TemplateFieldChanged(previous.BounceCount, template.BounceCount)) BounceCount = template.BounceCount;
        if (previous == null || TemplateFieldChanged(previous.BounceLoss, template.BounceLoss)) BounceLoss = template.BounceLoss;
        if (previous == null || TemplateFieldChanged(previous.LineWidth, template.LineWidth)) LineWidth = template.LineWidth;
        if (previous == null || TemplateFieldChanged(previous.SpillDistance, template.SpillDistance)) SpillDistance = template.SpillDistance;
        if (previous == null || TemplateFieldChanged(previous.SpillTargets, template.SpillTargets)) SpillTargets = template.SpillTargets;
        if (previous == null || TemplateFieldChanged(previous.ArcHeight, template.ArcHeight)) ArcHeight = template.ArcHeight;
        if (previous == null || TemplateFieldChanged(previous.Sound, template.Sound)) Sound = template.Sound;
        if (previous == null || TemplateFieldChanged(previous.SplashFullRadius, template.SplashFullRadius)) SplashFullRadius = template.SplashFullRadius;
        if (previous == null || TemplateFieldChanged(previous.SplashMediumRadius, template.SplashMediumRadius)) SplashMediumRadius = template.SplashMediumRadius;
        if (previous == null || TemplateFieldChanged(previous.SplashSmallRadius, template.SplashSmallRadius)) SplashSmallRadius = template.SplashSmallRadius;
        if (previous == null || TemplateFieldChanged(previous.SplashMediumFactor, template.SplashMediumFactor)) SplashMediumFactor = template.SplashMediumFactor;
        if (previous == null || TemplateFieldChanged(previous.SplashSmallFactor, template.SplashSmallFactor)) SplashSmallFactor = template.SplashSmallFactor;
        // SplashRadius switches the fallback mode off/on through its setter.
        // Restore authored ring mode when that setter ran, even if the mode value did not change.
        bool fallbackChanged = previous == null || TemplateFieldChanged(previous.SplashRadius, template.SplashRadius);
        if (fallbackChanged) SplashRadius = template.SplashRadius;
        if (fallbackChanged || previous.HasSplashRings != template.HasSplashRings)
            HasSplashRings = template.HasSplashRings;
    }

    static bool TemplateFieldChanged<T>(T previous, T template) =>
        !EqualityComparer<T>.Default.Equals(previous, template);
}
