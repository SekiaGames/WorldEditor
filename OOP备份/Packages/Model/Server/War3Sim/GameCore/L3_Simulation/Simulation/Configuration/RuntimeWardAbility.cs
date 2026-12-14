using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityWard（AOwd）：在目标点创建 DataA 个 UnitID 守卫。</summary>


public sealed class RuntimeWardAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public int WardCount=>Math.Max(0,GetLevelInt("DataA",0,1));
    public float WardDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public string WardUnitRawcode
    {
        get
        {
            string rawcode=GetLevelString("UnitID",0);
            return rawcode.Length>4?rawcode[..4]:rawcode;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>WardAbilitySystem.OnEffect(this,target,point);

}
