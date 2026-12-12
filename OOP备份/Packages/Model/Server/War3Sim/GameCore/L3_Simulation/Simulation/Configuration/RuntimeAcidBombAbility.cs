﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeAcidBombAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MoveReduction => GetLevelFloat("DataA", 0, 0f);
    public float AttackReduction => GetLevelFloat("DataB", 0, 0f);
    public float ArmorReduction => GetLevelFloat("DataC", 0, 0f);
    public float PrimaryDamage => Math.Max(0, GetLevelFloat("DataD", 0, 0f));
    public float SecondaryDamage => Math.Max(0, GetLevelFloat("DataE", 0, 0f));
    public float DamageInterval => Math.Max(World.TickSeconds, GetLevelFloat("DataF", 0, 0f));
    public float NormalDuration => Math.Max(0, GetLevelFloat("Dur", 0, 0f));
    public float HeroDuration => Math.Max(0, GetLevelFloat("HeroDur", 0, NormalDuration));
    public void RefreshAcidBombData()
    {
        int level=Math.Max(1,Level);
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshAcidBombData();
    public override void OnLevelDown()=>RefreshAcidBombData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true
        &&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        // 4bde00/6b5660 snapshot the six data fields and descriptor duration
        // into each missile. 49b330 reads those fields, not the live ability.
        float move=MoveReduction,attack=AttackReduction,armor=ArmorReduction;
        float primaryDamage=PrimaryDamage,secondaryDamage=SecondaryDamage,interval=DamageInterval;
        float normalDuration=NormalDuration,heroDuration=HeroDuration;
        float radius=ConfiguredAreaOfEffect;
        int level=Math.Max(1,Level);
        string rawcode=BuffRawcodes.FirstOrDefault()??"BNab";
        IRuntimeObjectData abilityData=ObjectData;
        TargetFlags targets=_allowedTargets;
        War3AbilityMissileOps.Create(Owner.World, Owner,target,MissileArt,
            MissileSpeed>0?MissileSpeed:900,MissileArc,
            (world,hit)=>ApplyAcid(world,hit,move,attack,armor,primaryDamage,secondaryDamage,
                interval,normalDuration,heroDuration,radius,level,rawcode,abilityData,targets),
            homing:MissileHoming);
    }
    bool CanHit(UnitLegacy unit,UnitLegacy source,TargetFlags targets)=>unit?.Alive==true&&!unit.Removed
        &&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),unit)
        &&unit.CanBeTargetedBy(source,targets,useHeroSpellRules:true);
    void ApplyAcid(World world,UnitLegacy primary,float move,float attack,float armor,
        float primaryDamage,float secondaryDamage,float interval,float normalDuration,float heroDuration,
        float radius,int level,string rawcode,IRuntimeObjectData abilityData,TargetFlags targets)
    {
        UnitLegacy source=Owner;
        if(!CanHit(primary,source,targets))return;
        using var query=RuntimeSpatialUnitQuery.RentAround(world,primary.Pos,radius);
        var candidates=query.Units;int count=0;
        for(int i=0;i<candidates.Count;i++)
        {UnitLegacy unit=candidates[i];if(CanHit(unit,source,targets)&&Vec2.Dist(unit.Pos,primary.Pos)<=radius)candidates[count++]=unit;}
        candidates.RemoveRange(count,candidates.Count-count);
        UnitLegacy caster=source.Removed?null:source;
        foreach(var unit in candidates)
        {
            foreach(var old in unit.Abilities.OfType<RuntimeAcidBombBuff>()
                .Where(b=>b.Rawcode==rawcode).ToArray())unit.RemoveAbility(old);
            var buff=new RuntimeAcidBombBuff(move,attack,armor,
                unit==primary?primaryDamage:secondaryDamage,interval)
                {Caster=caster,SourceAbility=this};
            var data=objects?.GetBuff(rawcode);
            if(data!=null)buff.BindBuffObjectData(rawcode,data,level,caster,this);
            else buff.BindObjectData(rawcode,abilityData,level);
            float duration=unit.UsesHeroSpellRules?heroDuration:normalDuration;
            buff.ApplyDuration(duration,duration);unit.AddAbility(buff);
        }
    }
}

public sealed class RuntimeAcidBombBuff(float moveReduction,float attackReduction,
    float armorReduction,float damage,float interval) : Buff
{
    float _speedReduction;
    internal float DamageAmount=>damage;
    internal float DamageInterval=>interval;
    internal double _nextDamageAt,_damageEndsAt;
    public override string Name=>"酸性炸弹";
    protected override void OnBuffAdd()
    {
        _speedReduction=Owner.MoveSpeed*moveReduction;
        Owner.SpeedBonus-=_speedReduction;Owner.AttackSpeedBonusPct-=attackReduction;
        Owner.ArmorBonus-=armorReduction;
        double start=Owner.World.Tick*(double)World.TickSeconds;
        // 5128d0 registers .01s d01e2, then 513a00 uses the saved DataF.
        _nextDamageAt=start+.01;
        _damageEndsAt=Permanent?double.PositiveInfinity:start+Math.Max(0,Duration);
    }
    public override void OnAdd()
    {
        base.OnAdd();
        RefreshExpiration(roundUp:true);
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_speedReduction;Owner.AttackSpeedBonusPct+=attackReduction;
        Owner.ArmorBonus+=armorReduction;
    }
}
