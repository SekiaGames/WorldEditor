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



public sealed class RuntimeRoarBuff(float damageIncreaseFactor,float armorBonus=0,float lifeRegeneration=0,float manaRegeneration=0) : Buff
{
    readonly Dictionary<int,int> _weaponContributions=new();
    float _appliedArmor;
    float _appliedLife,_appliedMana;
    // CBuffRoar +0x1e4 (Game.dll 0x4fbf20) returns true for every coefficient.
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Roar")??"Roar";
    public float DamageIncreaseFactor { get; private set; }=damageIncreaseFactor;
    public float ArmorBonus { get; private set; }=armorBonus;
    public float LifeRegeneration { get; private set; }=lifeRegeneration;
    public float ManaRegeneration { get; private set; }=manaRegeneration;

    public void RefreshRoar(float factor,float duration,UnitLegacy caster,Ability source,float armor=0,float life=0,float mana=0)
    {
        // 6288b0 -> 514320: replace fields/source, extend only; unlike Arej,
        // Roar refresh passes the raw duration with no .01 padding.
        RemoveRegeneration();RemoveArmorBonus();
        DamageIncreaseFactor=factor;ArmorBonus=armor;LifeRegeneration=life;ManaRegeneration=mana;Caster=caster;SourceAbility=source;
        ApplyArmorBonus();
        ReapplyDamageBonuses();
        ApplyRegeneration();
        if(duration<=0)
        {
            Duration=duration;Permanent=true;RefreshExpiration();return;
        }
        float remaining=Permanent?0:RemainingSeconds;
        Permanent=false;
        if(duration>remaining){Duration=duration;RefreshExpiration();}
    }

    protected override void OnBuffAdd(){ReapplyDamageBonuses();ApplyArmorBonus();ApplyRegeneration();}
    protected override void OnBuffRemove(){RemoveRegeneration();RemoveArmorBonus();RemoveDamageBonuses();}
    void ApplyRegeneration()
    {
        if(Owner==null)return;
        var config=Owner.World?.GameplayConfig??War3GameplayConfig.Default;
        // 606a50/606b60 register independent signed stat rates at abs(rate)>=.001.
        // These modifiers are independent of the unit's authored regeneration gate.
        if(Math.Abs(LifeRegeneration)>=.001f&&(!Owner.IsIllusion||config.IllusionsCanRestoreLife))
        {
            _appliedLife=LifeRegeneration;
            Owner.AlwaysLifeRegenBonus=ET.StandalonePathing.Core.NativeSoftFloat.Add(Owner.AlwaysLifeRegenBonus,_appliedLife);
        }
        if(Math.Abs(ManaRegeneration)>=.001f&&(!Owner.IsIllusion||config.IllusionsCanRestoreMana))
        {
            _appliedMana=ManaRegeneration;
            Owner.ManaRegen=ET.StandalonePathing.Core.NativeSoftFloat.Add(Owner.ManaRegen,_appliedMana);
        }
    }
    void RemoveRegeneration()
    {
        if(Owner!=null)
        {
            Owner.AlwaysLifeRegenBonus=ET.StandalonePathing.Core.NativeSoftFloat.Add(Owner.AlwaysLifeRegenBonus,-_appliedLife);
            Owner.ManaRegen=ET.StandalonePathing.Core.NativeSoftFloat.Add(Owner.ManaRegen,-_appliedMana);
        }
        _appliedLife=_appliedMana=0;
    }
    void ApplyArmorBonus()
    {
        // 6068c0/61e4e0: signed additive defense, with the illusion permission.
        if(Owner==null||Owner.IsIllusion
            &&!(Owner.World?.GameplayConfig??War3GameplayConfig.Default).IllusionsGetDefenseBonus)return;
        _appliedArmor=ArmorBonus;
        Owner.ArmorBonus=ET.StandalonePathing.Core.NativeSoftFloat.Add(Owner.ArmorBonus,_appliedArmor);
    }
    void RemoveArmorBonus()
    {
        if(Owner!=null)Owner.ArmorBonus=ET.StandalonePathing.Core.NativeSoftFloat.Add(Owner.ArmorBonus,-_appliedArmor);
        _appliedArmor=0;
    }
    void RemoveDamageBonuses()
    {
        foreach(var pair in _weaponContributions)Owner.WeaponAt(pair.Key).AbilityDamageBonus-=pair.Value;
        _weaponContributions.Clear();
    }
    public void ReapplyDamageBonuses()
    {
        RemoveDamageBonuses();
        if(Owner==null)return;
        int baseBonus=(int)Owner.Stats.TechDamageBonus
            +(int)(Owner.GetAbility<Hero>()?.PrimaryAttackDamageBonus??0);
        int weaponCount=Owner.WeaponList.Count;
        for(int index=0;index<weaponCount&&index<2;index++)
        {
            ref Weapon weapon=ref Owner.WeaponAt(index);
            if(weapon.DamageDice==0||weapon.PercentDamageBonusExcluded)continue;
            int basis=weapon.DamageBase+baseBonus;
            float mean=ET.StandalonePathing.Core.NativeSoftFloat.Add(basis,
                ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(weapon.DamageDice,
                    ET.StandalonePathing.Core.NativeSoftFloat.Add(
                        ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(weapon.DamageSides,.5f),.5f)));
            int bonus=(int)ET.StandalonePathing.Core.NativeSoftFloat.Add(
                ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(mean,DamageIncreaseFactor),.5f);
            if(bonus==0&&DamageIncreaseFactor!=0)bonus=DamageIncreaseFactor>0?1:-1;
            if(bonus<0)bonus=Math.Max(bonus,-(basis+weapon.DamageDice));
            weapon.AbilityDamageBonus+=bonus;_weaponContributions[index]=bonus;
        }
    }
    public void PrepareAttack(UnitLegacy target)
    {
        ReapplyDamageBonuses();return;
    }
    public override void OnTick(float dt)
    {
        ReapplyDamageBonuses();base.OnTick(dt);
    }
}
