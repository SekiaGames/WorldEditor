using System.Collections.Generic;
namespace ET.OpenWC3;


public partial struct Weapon
{
    // Preserve instance/technology modifiers; apply only fields changed in object data.
    internal void ApplyTypeTemplateDelta(bool hasPrevious, Weapon previous, Weapon template)
    {
        if (!hasPrevious || previous.NativeWeaponType != template.NativeWeaponType)
            _nativeWeaponType = template._nativeWeaponType;
        if (!hasPrevious || TemplateFieldChanged(previous.Enabled, template.Enabled)) Enabled = template.Enabled;
        if (!hasPrevious || TemplateFieldChanged(previous.ShowUI, template.ShowUI)) ShowUI = template.ShowUI;
        if (!hasPrevious || TemplateFieldChanged(previous.RootDisabled, template.RootDisabled)) RootDisabled = template.RootDisabled;
        if (!hasPrevious || TemplateFieldChanged(previous.Name, template.Name)) Name = template.Name;
        if (!hasPrevious || TemplateFieldChanged(previous.AttackType, template.AttackType)) AttackType = template.AttackType;
        if (!hasPrevious || TemplateFieldChanged(previous.WeaponType, template.WeaponType)) WeaponType = template.WeaponType;
        if (!hasPrevious || TemplateFieldChanged(previous.AttackDisableCategory, template.AttackDisableCategory)) AttackDisableCategory = template.AttackDisableCategory;
        if (!hasPrevious || TemplateFieldChanged(previous.CanTargetTrees, template.CanTargetTrees)) CanTargetTrees = template.CanTargetTrees;
        if (!hasPrevious || TemplateFieldChanged(previous.DamageBase, template.DamageBase)) DamageBase = template.DamageBase;
        if (!hasPrevious || TemplateFieldChanged(previous.DamageDice, template.DamageDice)) DamageDice = template.DamageDice;
        if (!hasPrevious || TemplateFieldChanged(previous.DamageSides, template.DamageSides)) DamageSides = template.DamageSides;
        if (!hasPrevious || TemplateFieldChanged(previous.PercentDamageBonusExcluded, template.PercentDamageBonusExcluded)) PercentDamageBonusExcluded = template.PercentDamageBonusExcluded;
        if (!hasPrevious || TemplateFieldChanged(previous.BaseCooldown, template.BaseCooldown)) BaseCooldown = template.BaseCooldown;
        if (!hasPrevious || TemplateFieldChanged(previous.Range, template.Range)) Range = template.Range;
        if (!hasPrevious || TemplateFieldChanged(previous.EnsnareRangeExcluded, template.EnsnareRangeExcluded)) EnsnareRangeExcluded = template.EnsnareRangeExcluded;
        if (!hasPrevious || TemplateFieldChanged(previous.RangeMotionBuffer, template.RangeMotionBuffer)) RangeMotionBuffer = template.RangeMotionBuffer;
        if (!hasPrevious || TemplateFieldChanged(previous.MinimumRange, template.MinimumRange)) MinimumRange = template.MinimumRange;
        if (!hasPrevious || TemplateFieldChanged(previous.DamagePoint, template.DamagePoint)) DamagePoint = template.DamagePoint;
        if (!hasPrevious || TemplateFieldChanged(previous.Backswing, template.Backswing)) Backswing = template.Backswing;
        if (!hasPrevious || TemplateFieldChanged(previous.MissileHoming, template.MissileHoming)) MissileHoming = template.MissileHoming;
        if (!hasPrevious || TemplateFieldChanged(previous.MissileSpeed, template.MissileSpeed)) MissileSpeed = template.MissileSpeed;
        if (!hasPrevious || TemplateFieldChanged(previous.MissileArt, template.MissileArt)) MissileArt = template.MissileArt;
        if (!hasPrevious || TemplateFieldChanged(previous.MissileLaunchX, template.MissileLaunchX)) MissileLaunchX = template.MissileLaunchX;
        if (!hasPrevious || TemplateFieldChanged(previous.MissileLaunchY, template.MissileLaunchY)) MissileLaunchY = template.MissileLaunchY;
        if (!hasPrevious || TemplateFieldChanged(previous.MissileLaunchZ, template.MissileLaunchZ)) MissileLaunchZ = template.MissileLaunchZ;
        if (!hasPrevious || TemplateFieldChanged(previous.MissileImpactZ, template.MissileImpactZ)) MissileImpactZ = template.MissileImpactZ;
        if (!hasPrevious || TemplateFieldChanged(previous.Targets, template.Targets)) Targets = template.Targets;
        if (!hasPrevious || TemplateFieldChanged(previous.RequiredAnimationProperty, template.RequiredAnimationProperty)) RequiredAnimationProperty = template.RequiredAnimationProperty;
        if (!hasPrevious || TemplateFieldChanged(previous.ForbiddenAnimationProperty, template.ForbiddenAnimationProperty)) ForbiddenAnimationProperty = template.ForbiddenAnimationProperty;
        if (!hasPrevious || TemplateFieldChanged(previous.Kind, template.Kind)) Kind = template.Kind;
        if (!hasPrevious || TemplateFieldChanged(previous.SplashFactor, template.SplashFactor)) SplashFactor = template.SplashFactor;
        if (!hasPrevious || TemplateFieldChanged(previous.BounceCount, template.BounceCount)) BounceCount = template.BounceCount;
        if (!hasPrevious || TemplateFieldChanged(previous.BounceLoss, template.BounceLoss)) BounceLoss = template.BounceLoss;
        if (!hasPrevious || TemplateFieldChanged(previous.LineWidth, template.LineWidth)) LineWidth = template.LineWidth;
        if (!hasPrevious || TemplateFieldChanged(previous.SpillDistance, template.SpillDistance)) SpillDistance = template.SpillDistance;
        if (!hasPrevious || TemplateFieldChanged(previous.SpillTargets, template.SpillTargets)) SpillTargets = template.SpillTargets;
        if (!hasPrevious || TemplateFieldChanged(previous.ArcHeight, template.ArcHeight)) ArcHeight = template.ArcHeight;
        if (!hasPrevious || TemplateFieldChanged(previous.Sound, template.Sound)) Sound = template.Sound;
        if (!hasPrevious || TemplateFieldChanged(previous.SplashFullRadius, template.SplashFullRadius)) SplashFullRadius = template.SplashFullRadius;
        if (!hasPrevious || TemplateFieldChanged(previous.SplashMediumRadius, template.SplashMediumRadius)) SplashMediumRadius = template.SplashMediumRadius;
        if (!hasPrevious || TemplateFieldChanged(previous.SplashSmallRadius, template.SplashSmallRadius)) SplashSmallRadius = template.SplashSmallRadius;
        if (!hasPrevious || TemplateFieldChanged(previous.SplashMediumFactor, template.SplashMediumFactor)) SplashMediumFactor = template.SplashMediumFactor;
        if (!hasPrevious || TemplateFieldChanged(previous.SplashSmallFactor, template.SplashSmallFactor)) SplashSmallFactor = template.SplashSmallFactor;
        // SplashRadius switches the fallback mode off/on through its setter.
        // Restore authored ring mode when that setter ran, even if the mode value did not change.
        bool fallbackChanged = !hasPrevious || TemplateFieldChanged(previous.SplashRadius, template.SplashRadius);
        if (fallbackChanged) SplashRadius = template.SplashRadius;
        if (fallbackChanged || previous.HasSplashRings != template.HasSplashRings)
            HasSplashRings = template.HasSplashRings;
    }

    static bool TemplateFieldChanged<T>(T previous, T template) =>
        !EqualityComparer<T>.Default.Equals(previous, template);
}
