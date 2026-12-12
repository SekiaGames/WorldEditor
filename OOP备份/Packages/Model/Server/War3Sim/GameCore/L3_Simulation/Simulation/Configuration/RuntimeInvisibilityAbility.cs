using System;
﻿namespace ET.OpenWC3.Game;

public sealed class RuntimeInvisibilityAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        InvisibilityAbilitySystem.CheckCanTarget(this,target,point);

    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>CheckTarget(target,point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        InvisibilityAbilitySystem.Apply(this,target,point,objects);
}



public sealed class RuntimeInvisibilityBuff(float transitionTime) : Buff
{
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Invisibility")??"Invisibility";
    public float TransitionTime=>transitionTime;

    public void RefreshDuration(float duration)
    {
        // 611920 uses timed-buff refresh 514320 for an existing Binv. It
        // extends expiry without removing the unit's invisibility contribution.
        Duration=duration<=0?0:Math.Max(duration,Permanent?0:RemainingSeconds);
        Permanent=duration<=0;
        RefreshExpiration();
    }

    protected override void OnBuffAdd()=>InvisibilityBuffSystem.OnAdd(this);

    protected override void OnBuffRemove()=>InvisibilityBuffSystem.OnRemove(this);

    public override void OnOwnerActionStarted()=>InvisibilityBuffSystem.OnOwnerActionStarted(this);
}
