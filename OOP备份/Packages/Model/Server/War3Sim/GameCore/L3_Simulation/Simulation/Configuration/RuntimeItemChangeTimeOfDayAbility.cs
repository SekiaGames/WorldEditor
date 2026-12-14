using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityItemChangeTOD（AIct）：在持续时间内覆盖可见昼夜时刻。</summary>


public sealed class RuntimeItemChangeTimeOfDayAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int Hour=>GetLevelInt("DataA",0,0);
    public int Minute=>GetLevelInt("DataB",0,0);
    public float Duration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public double ChangedTimeOfDay=>((Hour%24)+24)%24+Math.Clamp(Minute,0,59)/60d;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>ItemChangeTimeOfDayAbilitySystem.OnEffect(this,target,point);

}
