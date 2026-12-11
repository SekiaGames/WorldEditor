﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAntiMagicShell（Aams）：反召唤伤害，或为普通单位建立魔法吸收层。</summary>


public sealed class RuntimeAntiMagicShellAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float SummonedUnitDamage { get; private set; }
    public float MagicDamageReduction { get; private set; }
    public float ShieldLife { get; private set; }
    public float ManaLoss { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string ShellBuffRawcode { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshAntiMagicShellData()
    {
        int level=Math.Max(1,Level);
        SummonedUnitDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        MagicDamageReduction=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0),0,1);
        ShieldLife=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0));
        ManaLoss=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration));
        var buffs=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level)
            .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        // Original 6112f0 selects buff index 1 when DataC supplies an absorb pool.
        ShellBuffRawcode=Normalize(buffs.ElementAtOrDefault(ShieldLife>0&&buffs.Length>1?1:0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetRules.Relations;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshAntiMagicShellData();
    public override void OnLevelDown()=>RefreshAntiMagicShellData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
        &&(target.Identity.Is(Classification.Summoned)
            ||War3UnitBridge.FindAntiMagicShell(target)==null);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        if(target.Identity.Is(Classification.Summoned))
        {
            target.Mana=Math.Max(0,target.Mana-ManaLoss);
            if(SummonedUnitDamage>0)target.TakeDamage(new DamageData
            {
                Source=Owner,Amount=SummonedUnitDamage,
                AttackType=AttackType.Spells,DamageType=DamageType.Magic,
            });
            return;
        }
        float duration=target.IsHero?HeroDuration:NormalDuration;
        War3UnitBridge.ApplyAntiMagicShell(target,MagicDamageReduction,ShieldLife,
            duration,Owner?.SimulationId??0);
        var display=new AbilityDisplayBuff(true);
        BuffTypeData displayData=objects?.GetBuff(ShellBuffRawcode);
        if(displayData!=null)display.BindBuffObjectData(ShellBuffRawcode,displayData,
            Math.Max(1,Level),Owner,this);
        else {display.BindObjectData(ShellBuffRawcode,ObjectData,Math.Max(1,Level));display.SourceAbility=this;}
        display.Duration=duration;display.Permanent=duration<=0;
        target.AddAbility(display);
    }

    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}





