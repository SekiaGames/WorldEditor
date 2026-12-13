using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityTrueSight（AItb）：立即揭示范围内合法目标一段时间。</summary>


public sealed class RuntimeTrueSightAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal TargetFlags AllowedTargetsInternal=>_allowedTargets;
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int DetectionType { get; private set; }
    public float RevealDuration { get; private set; }
    public string RevealBuffRawcode { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshTrueSightData()
    {
        int level=Math.Max(1,Level);
        DetectionType=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0);
        RevealDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        RevealBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(RevealBuffRawcode.Length>4)RevealBuffRawcode=RevealBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
            _allowedTargets|=TargetFlags.Alive;
    }

    public override void OnLevelUp()=>RefreshTrueSightData();
    public override void OnLevelDown()=>RefreshTrueSightData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>TrueSightAbilitySystem.OnEffect(this,target,point);

}




