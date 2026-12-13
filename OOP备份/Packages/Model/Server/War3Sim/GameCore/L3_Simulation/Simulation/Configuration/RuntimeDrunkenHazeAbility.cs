using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Drunken Haze（ANdh）：目标区域内单位获得未命中率和移动减速。</summary>

public sealed class RuntimeDrunkenHazeAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.UnitOrPoint;
    public float FireDamageIncrease { get; private set; }
    public float MissChance { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string HazeBuffRawcode { get; private set; }="";

    public void RefreshDrunkenHazeData()
    {
        int level=Math.Max(1,Level);
        FireDamageIncrease=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0);
        MissChance=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0),0,1);
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        HazeBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(HazeBuffRawcode.Length>4)HazeBuffRawcode=HazeBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshDrunkenHazeData();
    public override void OnLevelDown()=>RefreshDrunkenHazeData();
    public override void OnEffect(UnitLegacy target,Vec2 point)=>DrunkenHazeAbilitySystem.OnEffect(this,target,point);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target==null||target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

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
