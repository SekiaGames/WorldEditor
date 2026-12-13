using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Afla: a delayed reveal at the ordered map point.</summary>


public sealed class RuntimeFlareAbility:Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&float.IsFinite(point.X)&&float.IsFinite(point.Y);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>FlareAbilitySystem.OnEffect(this,target,point);

}
