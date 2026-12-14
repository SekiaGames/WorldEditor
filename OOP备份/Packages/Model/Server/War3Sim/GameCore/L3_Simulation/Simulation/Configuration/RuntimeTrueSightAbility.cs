using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityTrueSight（AItb）：立即揭示范围内合法目标一段时间。</summary>


public sealed class RuntimeTrueSightAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int DetectionType=>GetLevelInt("DataA",0,0);
    public float RevealDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public string RevealBuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargetsInternal=>AllowedTargets;
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if((targets&TargetRules.Relations)==0)targets|=TargetFlags.Enemy;
        if((targets&TargetRules.Shapes)==0)targets|=TargetFlags.Ground|TargetFlags.Air;
        if((targets&(TargetFlags.Alive|TargetFlags.Dead))==0)targets|=TargetFlags.Alive;
        return targets; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>TrueSightAbilitySystem.OnEffect(this,target,point);

}




