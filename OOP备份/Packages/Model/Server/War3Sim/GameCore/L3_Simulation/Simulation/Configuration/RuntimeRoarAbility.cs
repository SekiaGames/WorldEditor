using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Roar（Aroa）：范围内目标获得攻击、护甲和生命/法力回复 Buff。</summary>


public sealed class RuntimeRoarAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float DamageIncreaseFactor { get; private set; }
    public float ArmorBonus { get; private set; }
    public float LifeRegeneration { get; private set; }
    public float ManaRegeneration { get; private set; }
    public bool AllowsRecipientsWithoutAttack { get; private set; }
    public int TargetLimit { get; private set; }
    public bool PreferSharedSpellRecipients { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string RoarBuffRawcode { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;
    public override void OnCombatAlarm(UnitLegacy attacker, UnitLegacy protectedUnit)
        => RuntimeDruidSpellAi.React(this, attacker, protectedUnit);

    public void RefreshRoarData()
    {
        int level=Math.Max(1,Level);
        DamageIncreaseFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0);
        // 4e6db0 checks the attack ability pointer, not enabled weapons or
        // DataA. Armor/regeneration can make attackless recipients eligible.
        ArmorBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        LifeRegeneration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        ManaRegeneration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
        AllowsRecipientsWithoutAttack=ArmorBonus!=0
            ||LifeRegeneration!=0;
        TargetLimit=(int)RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataG",level,0);
        PreferSharedSpellRecipients=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataF",level,0)!=0;
        NormalDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0);
        HeroDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration);
        RoarBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(RoarBuffRawcode.Length>4)RoarBuffRawcode=RoarBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive
                |TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshRoarData();
    public override void OnLevelDown()=>RefreshRoarData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&(TargetLimit==0||EligibleRecipients().Any());

    IEnumerable<UnitLegacy> EligibleRecipients()
    {
        if(Owner?.World==null)return Array.Empty<UnitLegacy>();
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        IEnumerable<UnitLegacy> units=radius<=0?new[]{Owner}:RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,radius);
        return units
            .Where(unit=>unit.Alive&&!unit.Removed
                &&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
                &&(unit.Attack!=null||AllowsRecipientsWithoutAttack)
                &&Vec2.Dist(Owner.Pos,unit.Pos)<=radius)
            .OrderBy(unit=>unit.SimulationId);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        IEnumerable<UnitLegacy> candidates=EligibleRecipients();
        if(TargetLimit!=0)
        {
            // 4ff6a0: distance, existing expiry (-1 for untimed), descending
            // agent id. 4e41b0 first compares directional sharing (67c450).
            candidates=candidates.OrderByDescending(unit=>PreferSharedSpellRecipients
                    &&world.SharedSpellsQuery(Owner,unit))
                .ThenBy(DistanceScore).ThenBy(RemainingScore)
                .ThenByDescending(unit=>unit.SimulationId);
            if(TargetLimit>0)candidates=candidates.Take(TargetLimit);
        }
        foreach(UnitLegacy candidate in candidates.ToArray())
        {
            if(!candidate.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true))continue;
            if(candidate.Attack==null&&!AllowsRecipientsWithoutAttack)continue;
            float duration=candidate.UsesHeroSpellRules?HeroDuration:NormalDuration;
            RuntimeRoarBuff existing=candidate.Abilities.OfType<RuntimeRoarBuff>()
                .FirstOrDefault(buff=>buff.Rawcode.Equals(RoarBuffRawcode,StringComparison.OrdinalIgnoreCase));
            if(existing!=null)
            {
                existing.RefreshRoar(DamageIncreaseFactor,duration,Owner,this,ArmorBonus,LifeRegeneration,ManaRegeneration);
                continue;
            }
            var buff=new RuntimeRoarBuff(DamageIncreaseFactor,ArmorBonus,LifeRegeneration,ManaRegeneration);
            BuffTypeData data=objects?.GetBuff(RoarBuffRawcode);
            if(data!=null)buff.BindBuffObjectData(RoarBuffRawcode,data,
                Math.Max(1,Level),Owner,this);
            else buff.BindObjectData(RoarBuffRawcode,ObjectData,
                Math.Max(1,Level));
            // 4ef7c0 uses 5e38f0 for heroes and resistant skin. Unlike
            // Rejuvenation, 61f670 passes the duration without .01 padding.
            buff.Caster=Owner;buff.SourceAbility=this;
            buff.Duration=duration;
            buff.Permanent=buff.Duration<=0;
            candidate.AddAbility(buff);
        }
    }

    float DistanceScore(UnitLegacy unit)
    {
        float x=ET.StandalonePathing.Core.NativeSoftFloat.Add(unit.Pos.X,-Owner.Pos.X);
        float y=ET.StandalonePathing.Core.NativeSoftFloat.Add(unit.Pos.Y,-Owner.Pos.Y);
        return ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(x,x),
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(y,y));
    }
    float RemainingScore(UnitLegacy unit)
    {
        var buff=unit.Abilities.OfType<RuntimeRoarBuff>()
            .FirstOrDefault(buff=>buff.Rawcode.Equals(RoarBuffRawcode,StringComparison.OrdinalIgnoreCase));
        return buff==null?0:buff.Permanent?-1:buff.RemainingSeconds;
    }
}



public sealed class RuntimeRoarBuff : Buff
{
    public RuntimeRoarBuff(float damageIncreaseFactor,float armorBonus=0,
        float lifeRegeneration=0,float manaRegeneration=0)
    {
        InitialDamageFactor=damageIncreaseFactor;
        InitialArmorBonus=armorBonus;
        InitialLifeRegeneration=lifeRegeneration;
        InitialManaRegeneration=manaRegeneration;
    }

    internal float InitialDamageFactor { get; }
    internal float InitialArmorBonus { get; }
    internal float InitialLifeRegeneration { get; }
    internal float InitialManaRegeneration { get; }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Roar")??"Roar";
    public float DamageIncreaseFactor=>RoarBuffSystem.DamageFactor(this);
    public float ArmorBonus=>RoarBuffSystem.ArmorBonus(this);
    public float LifeRegeneration=>RoarBuffSystem.LifeRegeneration(this);
    public float ManaRegeneration=>RoarBuffSystem.ManaRegeneration(this);

    public void RefreshRoar(float factor,float duration,UnitLegacy caster,Ability source,
        float armor=0,float life=0,float mana=0)=>
        RoarBuffSystem.RefreshRoar(this,factor,duration,caster,source,armor,life,mana);

    protected override void OnBuffAdd()=>RoarBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>RoarBuffSystem.OnBuffRemove(this);
    public void ReapplyDamageBonuses()=>RoarBuffSystem.ReapplyDamageBonuses(this);
    public void PrepareAttack(UnitLegacy target)=>RoarBuffSystem.ReapplyDamageBonuses(this);
    internal void RefreshRoarExpiration()=>RefreshExpiration();
}
