﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Cripple（Acri）：DataA/B/C 分别降低移动速度、攻击速度和输出伤害。</summary>


public sealed class RuntimeCrippleAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeCrippleAbility(War3ObjectData objects) { this.objects = objects;  }
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public float DamageReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string CrippleBuffRawcode { get; private set; }="";

    public void RefreshCrippleData()
    {
        int level=Math.Max(1,Level);
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        DamageReduction=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0),0,1);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        CrippleBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(CrippleBuffRawcode.Length>4)CrippleBuffRawcode=CrippleBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Organic
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshCrippleData();
    public override void OnLevelDown()=>RefreshCrippleData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        float duration=target.IsHero?HeroDuration:NormalDuration;
        War3UnitBridge.ApplyStatBuff(target,CrippleBuffRawcode,
            -target.MoveSpeedBase*MoveSpeedReduction,-AttackSpeedReduction,1f,
            1f-DamageReduction,1f,duration,true);
        var display=new AbilityDisplayBuff(false);
        BuffTypeData data=objects?.GetBuff(CrippleBuffRawcode);
        if(data!=null)display.BindBuffObjectData(CrippleBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else display.BindObjectData(CrippleBuffRawcode,ObjectData,
            Math.Max(1,Level));
        display.Duration=duration;
        display.Permanent=duration<=0;
        target.AddAbility(display);
    }
}
