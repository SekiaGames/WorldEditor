﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityEntanglingRoots（AEer）：定身并每秒造成 DataA 魔法伤害。</summary>


public sealed class RuntimeEntanglingRootsAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DamagePerSecond { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public float TechDurationBonus { get; set; }
    public string RootsBuffRawcode { get; private set; }="";
    public void RefreshEntanglingRootsData()
    {
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration));
        RootsBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)_allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)_allowedTargets|=TargetFlags.Ground;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshEntanglingRootsData();
    public override void OnLevelDown()=>RefreshEntanglingRootsData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        foreach(RuntimeEntanglingRootsBuff old in target.Abilities
                    .OfType<RuntimeEntanglingRootsBuff>().ToArray())
            target.RemoveAbility(old);
        var buff=new RuntimeEntanglingRootsBuff(DamagePerSecond);
        BuffTypeData data=objects?.GetBuff(RootsBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(RootsBuffRawcode,data,Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(RootsBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=target.UsesHeroSpellRules?HeroDuration:NormalDuration;
        target.AddAbility(buff);
    }
    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}



public sealed class RuntimeEntanglingRootsBuff : Buff
{
    readonly float damagePerSecond;
    public RuntimeEntanglingRootsBuff(float damagePerSecond) { this.damagePerSecond = damagePerSecond; _positive = false; }
    public override bool BlocksWebAutoCast=>true;
    float _damageTimer=1;
    bool _controlApplied,_attackDisabled;
    public override string Name=>ObjectData?.GetString("Bufftip","Entangling Roots")
        ??"Entangling Roots";
    protected override void OnBuffAdd()
    {
        if(_controlApplied)return;
        _controlApplied=true;
        Owner.AddState(StateModType.Snare);
        // 5caaf0 -> 46f270 owns one attack-disable reference independently
        // of movement. Its zero crossing invokes 47a470 and cancels windup.
        if(Owner.Attack!=null)
        {
            bool first=!Owner.Disarmed;
            Owner.AddState(StateModType.Disarm);_attackDisabled=true;
            if(first)Owner.Attack.Reset();
        }
    }
    protected override void OnBuffRemove()
    {
        if(!_controlApplied)return;
        _controlApplied=false;
        Owner.RemoveState(StateModType.Snare);
        if(_attackDisabled){_attackDisabled=false;Owner.RemoveState(StateModType.Disarm);}
    }
    public override void OnTick(float dt)
    {
        _damageTimer-=dt;
        if(_damageTimer<=0&&Owner.Alive)
        {
            _damageTimer+=1;
            if(damagePerSecond>0)Owner.TakeDamage(new DamageData
            {
                Source=Caster,Amount=damagePerSecond,
                AttackType=AttackType.Spells,DamageType=DamageType.Magic,
            });
        }
        if(Owner.Alive)base.OnTick(dt);
    }
}
