using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityRevenge (Arng): explode the caster, then apply two damage rings.</summary>


public sealed class RuntimeRevengeAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;

    // 4e6350: normal spell admission, then owner +5c bit100 rejection.
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&Owner!=null&&!Owner.NativeDeadOrRemoved100;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>RevengeAbilitySystem.OnEffect(this,target,point);

}
