﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Unholy Frenzy（Auhf）：交战中的友军获得攻速，同时持续损失生命。</summary>


public sealed class RuntimeUnholyFrenzyAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeUnholyFrenzyAbility(War3ObjectData objects) { this.objects = objects;  }
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float AttackSpeedFactor { get; private set; }
    public float DamagePerSecond { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string FrenzyBuffRawcode { get; private set; }="";

    public void RefreshUnholyFrenzyData()
    {
        int level=Math.Max(1,Level);
        AttackSpeedFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        DamagePerSecond=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        NormalDuration=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration));
        FrenzyBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Ally
                |TargetFlags.Self|TargetFlags.Organic|TargetFlags.Alive
                |TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshUnholyFrenzyData();
    public override void OnLevelDown()=>RefreshUnholyFrenzyData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {target=null;point=default;return false;}
    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)
            return false;
        target=RuntimeSpatialUnitQuery.InCastRange(Owner,CastRange).Where(unit=>Owner.World.AreAllied(Owner,unit)&&CheckTarget(unit,unit.Pos)
                &&Owner.DistanceTo(unit)<=CastRange
                &&unit.CurrentTarget() is { Alive:true } enemy
                &&Owner.World.AreEnemies(unit,enemy)
                &&!unit.Abilities.OfType<RuntimeUnholyFrenzyBuff>().Any())
            .OrderByDescending(unit=>unit.IsHero)
            .ThenBy(unit=>Owner.DistanceTo(unit))
            .ThenBy(unit=>unit.SimulationId).FirstOrDefault();
        point=target?.Pos??default;
        return target!=null&&CheckCanUse(target,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        foreach(RuntimeUnholyFrenzyBuff old in target.Abilities
                    .OfType<RuntimeUnholyFrenzyBuff>().ToArray())
            target.RemoveAbility(old);
        var buff=new RuntimeUnholyFrenzyBuff(AttackSpeedFactor,DamagePerSecond)
        {
            Caster=Owner,
            SourceAbility=this,
        };
        BuffTypeData data=objects?.GetBuff(FrenzyBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(FrenzyBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(FrenzyBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=target.IsHero?HeroDuration:NormalDuration;
        target.AddAbility(buff);
    }

    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}


public sealed class RuntimeUnholyFrenzyBuff(
    float attackSpeedFactor,float damagePerSecond) : Buff
{
    float _damageTimer;
    public override string Name=>ObjectData?.GetString("Bufftip","Unholy Frenzy")
        ??"Unholy Frenzy";
    protected override void OnBuffAdd()
    {
        Owner.AttackSpeedBonusPct+=attackSpeedFactor;
        _damageTimer=1f;
    }
    protected override void OnBuffRemove()
    {
        Owner.AttackSpeedBonusPct-=attackSpeedFactor;
        _damageTimer=0;
    }
    public override void OnTick(float dt)
    {
        _damageTimer-=Math.Max(0,dt);
        while(_damageTimer<=0&&Owner.Alive)
        {
            _damageTimer+=1f;
            if(damagePerSecond>0)Owner.TakeDamage(new DamageData
            {
                Source=Caster,
                Amount=damagePerSecond,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Universal,
            });
        }
        base.OnTick(dt);
    }
}

/// <summary>Auco turns the caster into a tracking collision payload.</summary>


public sealed class RuntimeUnstableConcoctionAbility : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    protected override bool SpawnSpecialArtsOnCast=>false;
    public bool InFlight { get; private set; }
    public float TargetDamage { get; private set; }
    public float FullDamageRadius { get; private set; }
    public float FullDamage=>TargetDamage;
    public float PartialDamageRadius { get; private set; }
    public float PartialDamage { get; private set; }
    public float MaximumSplashDamage { get; private set; }
    public float MovementSpeedBonus { get; private set; }
    public void RefreshUnstableConcoctionData()
    {
        int level=Math.Max(1,Level);
        FullDamageRadius=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        TargetDamage=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        PartialDamageRadius=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        PartialDamage=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
        MaximumSplashDamage=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0);
        MovementSpeedBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataF",level,0);
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)_allowedTargets=TargetFlags.Air|TargetFlags.Enemy;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshUnstableConcoctionData();
    public override void OnLevelDown()=>RefreshUnstableConcoctionData();
    internal static bool Matches(UnitLegacy source,UnitLegacy target,TargetFlags targets)=>MatchesTarget(source,target,targets);

    internal void ClearInFlight()=>InFlight=false;

    static bool MatchesTarget(UnitLegacy source,UnitLegacy target,TargetFlags targets)
        =>target.CanBeTargetedBy(source,targets,ignoreVisibility:true,useHeroSpellRules:true);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>!InFlight&&target?.Alive==true
        &&!target.Removed&&!target.Ethereal&&MatchesTarget(Owner,target,_allowedTargets);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
        =>TryAcquireComputerTarget(out target,out point);
    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||InFlight||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        target=RuntimeSpatialUnitQuery.InCastRange(Owner,CastRange).Where(unit=>CheckTarget(unit,unit.Pos)&&Owner.DistanceTo(unit)<=CastRange)
            .OrderBy(unit=>Owner.DistanceTo(unit)).ThenBy(unit=>unit.SimulationId).FirstOrDefault();
        point=target?.Pos??default;return target!=null&&CheckCanUse(target,point);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.Alive!=true||Owner.World==null||!CheckTarget(target,point))return;
        InFlight=true;
        War3UnstableConcoctionOps.Begin(Owner.World,this,target,_allowedTargets,TargetDamage,
            FullDamageRadius,PartialDamageRadius,PartialDamage,MaximumSplashDamage,
            Math.Max(1,Owner.MoveSpeed+MovementSpeedBonus),SpecialArts.ToArray());
    }
    public static float LimitSplash(float damage,float maximum,int candidates)
        =>maximum!=0&&candidates>0&&damage*candidates>maximum?maximum/candidates:damage;
}
