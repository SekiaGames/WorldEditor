﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityFireBolt（ANfb）：投射物命中造成 DataA 伤害和限时眩晕。</summary>


public sealed class RuntimeFireBoltAbility : Ability
{
    readonly War3ObjectData objects;
    TargetFlags _allowedTargets;
    // CAbilityFireBolt's native order getter is 852231 (firebolt).
    public RuntimeFireBoltAbility(War3ObjectData objects)
    {this.objects=objects;OrderId="firebolt";}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float Damage { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string StunBuffRawcode { get; private set; }="";

    public void RefreshFireBoltData()
    {
        int level=Math.Max(1,Level);
        Damage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        StunBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(StunBuffRawcode.Length>4)StunBuffRawcode=StunBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshFireBoltData();
    public override void OnLevelDown()=>RefreshFireBoltData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||target?.Alive!=true)return;
        // FireBolt shares 56E3F0 -> 56EA20 with Storm Bolt. DataA and the
        // selected duration enter the missile constructor before flight.
        bool hero=target.UsesHeroSpellRules
            ||target.TypeLevel>5&&objects?.Get(target.TypeId)?.GetString("race")=="creeps";
        float damage=Damage;
        float duration=hero?HeroDuration:NormalDuration;
        int level=Math.Max(1,Level);
        string buffRawcode=StunBuffRawcode;
        War3AbilityMissileOps.Create(Owner.World, Owner,target,MissileArt,
            MissileSpeed>0?MissileSpeed:1000,MissileArc,
            (world,hit)=>Impact(world,hit,damage,duration,level,buffRawcode),
            homing:MissileHoming);
    }
    void Impact(World world,UnitLegacy target,float damage,float duration,int level,string buffRawcode)
    {
        if(target?.Alive!=true)return;
        if(damage>0)target.TakeDamage(new DamageData
        {
            Source=Owner,
            Amount=damage,
            AttackType=AttackType.Spells,
            // CAbilityFireBolt +42C = 56D490: 1<<8 (Fire).
            DamageType=DamageType.Fire,
        });
        if(!target.Alive)return;
        // 56B690 queries BPSE independent of the authored BuffID. Existing
        // Pause is refreshed; a zero duration still calls its initializer.
        var existing=target.Abilities.OfType<StunBuff>()
            .FirstOrDefault(buff=>buff.NativeClassId=="BPSE");
        if(existing!=null)
        {
            existing.Caster=Owner;existing.SourceAbility=this;
            existing.RefreshDuration(duration);
            return;
        }
        var stun=new StunBuff(duration){NativeClassId="BPSE",Permanent=duration<=0};
        BuffTypeData data=objects?.GetBuff(buffRawcode);
        if(data!=null)stun.BindBuffObjectData(buffRawcode,data,
            level,Owner,this);
        else stun.BindObjectData(buffRawcode,ObjectData,level);
        stun.Duration=duration;
        target.AddAbility(stun);
    }
}
