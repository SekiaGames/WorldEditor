using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Drunken Haze（ANdh）：目标区域内单位获得未命中率和移动减速。</summary>

public sealed class RuntimeDrunkenHazeAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.UnitOrPoint;
    public float FireDamageIncrease=>GetLevelFloat("DataA",0,0);
    public float MissChance=>Math.Clamp(GetLevelFloat("DataB",0,0),0,1);
    public float MoveSpeedReduction=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string HazeBuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>DrunkenHazeAbilitySystem.OnEffect(this,target,point);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target==null||target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

}

public sealed class RuntimeDrunkenHazeBuff(
    float missChance,float moveSpeedReduction,float fireDamageIncrease) : Buff
{
    internal float MoveSpeedReduction=>moveSpeedReduction;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Drunken Haze")??"Drunken Haze";
    public float MissChance=>missChance;
    public float FireDamageIncrease=>fireDamageIncrease;

    protected override void OnBuffAdd()=>DrunkenHazeBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>DrunkenHazeBuffSystem.OnBuffRemove(this);
    public void ApplyOutgoingDamage(ref DamageData d)
    {
        if(d.IsAttack&&!d.CannotMiss&&Owner.World.Rng.NextSingle()<missChance)
            d.DamageMultiplier=0;
    }
}
