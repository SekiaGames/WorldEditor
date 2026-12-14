using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Roar（Aroa）：范围内目标获得攻击、护甲和生命/法力回复 Buff。</summary>

public sealed class RuntimeRoarAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float DamageIncreaseFactor=>GetLevelFloat("DataA",0,0);
    // 4e6db0 checks the attack ability pointer, not enabled weapons or
    // DataA. Armor/regeneration can make attackless recipients eligible.
    public float ArmorBonus=>GetLevelFloat("DataB",0,0);
    public float LifeRegeneration=>GetLevelFloat("DataC",0,0);
    public float ManaRegeneration=>GetLevelFloat("DataD",0,0);
    public bool AllowsRecipientsWithoutAttack=>ArmorBonus!=0||LifeRegeneration!=0;
    public int TargetLimit=>(int)GetLevelFloat("DataG",0,0);
    public bool PreferSharedSpellRecipients=>GetLevelFloat("DataF",0,0)!=0;
    public float NormalDuration=>GetLevelFloat("Dur",0,0);
    public float HeroDuration=>GetLevelFloat("HeroDur",0,NormalDuration);
    public string RoarBuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    public override void OnCombatAlarm(UnitLegacy attacker, UnitLegacy protectedUnit)
        => RuntimeDruidSpellAi.React(this, attacker, protectedUnit);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&(TargetLimit==0||EligibleRecipients().Any());

    internal IEnumerable<UnitLegacy> EligibleRecipients()
    {
        if(Owner?.World==null)return Array.Empty<UnitLegacy>();
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        IEnumerable<UnitLegacy> units=radius<=0?new[]{Owner}:RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,radius);
        return units
            .Where(unit=>unit.Alive&&!unit.Removed
                &&unit.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
                &&(unit.Attack!=null||AllowsRecipientsWithoutAttack)
                &&Vec2.Dist(Owner.Pos,unit.Pos)<=radius)
            .OrderBy(unit=>unit.SimulationId);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>RoarAbilitySystem.OnEffect(this,target,point);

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
