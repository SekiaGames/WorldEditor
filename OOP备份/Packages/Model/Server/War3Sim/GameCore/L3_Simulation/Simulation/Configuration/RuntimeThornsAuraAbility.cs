﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAuraThorns（AEah）：范围内友军受到近战普通类型伤害时反弹伤害。</summary>

public sealed class RuntimeThornsAuraAbility(War3ObjectData objects)
    : AuraAbility
{
    TargetFlags _allowedTargets;
    public float ReturnedDamage { get; private set; }
    public bool Percentage { get; private set; }
    public string AuraBuffRawcode { get; private set; }="";

    public void RefreshThornsAuraData()
    {
        int level=Math.Max(1,Level);
        ReturnedDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        Percentage=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataB",level,1)!=0;
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,ConfiguredAreaOfEffect));
        AuraBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(AuraBuffRawcode.Length>4)AuraBuffRawcode=AuraBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshThornsAuraData();
    public override void OnLevelDown()=>RefreshThornsAuraData();
    protected override bool CanAffect(UnitLegacy target)
    {
        return target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    }
    protected override AuraBuff CreateBuff(UnitLegacy source,UnitLegacy target,int level)
    {
        var buff=new RuntimeThornsAuraBuff(ReturnedDamage,Percentage)
        {
            Source=source,Duration=CheckInterval+.1f,
        };
        BuffTypeData data=objects?.GetBuff(AuraBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(
            AuraBuffRawcode,data,level,source,this);
        else buff.BindObjectData(AuraBuffRawcode,ObjectData,level);
        return buff;
    }
}


public sealed class RuntimeThornsAuraBuff(
    float returnedDamage,bool percentage) : AuraBuff
{
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Thorns Aura")??"Thorns Aura";
    public float ReturnedDamage=>returnedDamage;
    public bool Percentage=>percentage;
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
}
