﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeAcidBombAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MoveReduction { get; private set; }
    public float AttackReduction { get; private set; }
    public float ArmorReduction { get; private set; }
    public float PrimaryDamage { get; private set; }
    public float SecondaryDamage { get; private set; }
    public float DamageInterval { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public void RefreshAcidBombData()
    {
        int level=Math.Max(1,Level);
        MoveReduction=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        AttackReduction=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        ArmorReduction=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        PrimaryDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0));
        SecondaryDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0));
        DamageInterval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataF",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration));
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
    double _nextDamageAt,_damageEndsAt;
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
    public override void OnTick(float dt)
    {
        double now=Owner.World.Tick*(double)World.TickSeconds;
        while(now+.000001>=_nextDamageAt&&_nextDamageAt<_damageEndsAt
            &&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            _nextDamageAt+=Math.Max(World.TickSeconds,interval);
            // Native +374 returns mask 0x02000000 (JASS type25), despite
            // the ability's name. Keep that event/damage identity intact.
            Owner.TakeDamage(new DamageData{Source=Caster?.Removed==true?null:Caster,Amount=damage,
                AttackType=AttackType.Spells,DamageType=DamageType.ShadowStrike});
        }
        // Lethal damage already removes buffs through OnDeath.
        if(Owner.Alive)base.OnTick(dt);
    }
}
