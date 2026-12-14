using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Cripple（Acri）：DataA/B/C 分别降低移动速度、攻击速度和输出伤害。</summary>


public sealed class RuntimeCrippleAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeCrippleAbility(War3ObjectData objects) { this.objects = objects;  }
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MoveSpeedReduction=>Math.Max(0,GetLevelFloat(
        "DataA",0,0));
    public float AttackSpeedReduction=>Math.Max(0,GetLevelFloat(
        "DataB",0,0));
    public float DamageReduction=>Math.Clamp(GetLevelFloat(
        "DataC",0,0),0,1);
    public float NormalDuration=>Math.Max(0,GetLevelFloat(
        "Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat(
        "HeroDur",0,NormalDuration));
    public string CrippleBuffRawcode
    {
        get
        {
            string rawcode=GetLevelString("BuffID",0);
            return rawcode.Length>4?rawcode[..4]:rawcode;
        }
    }
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if(targets==TargetFlags.None)
                targets=TargetFlags.Ground|TargetFlags.Air
                    |TargetFlags.Enemy|TargetFlags.Organic
                    |TargetFlags.Alive|TargetFlags.Vulnerable;
            return targets;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>CrippleAbilitySystem.OnEffect(this,target,point);

}
