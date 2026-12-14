using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Aven captures poison on the missile; DataD selects stacked attributes.</summary>


public class RuntimeVenomSpearAbility(War3ObjectData objects,bool slowPoisonStacking=false) : Ability
{
    public int AttackEffectPriority=>0x18; // CAbilitySlowPoison 543660.

    public override bool IsPassive=>true;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float DamagePerSecond=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float MoveSpeedReduction=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float AttackSpeedReduction=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public int StackingType=>GetLevelInt("DataD",0,0);
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public IReadOnlyList<string> VenomBuffRawcodes=>GetLevelString("BuffID",0)
        .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
        .Where(value=>value.Length>=4).Select(value=>value[..4])
        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public string AttackPoisonBuffRawcode=>slowPoisonStacking&&(StackingType&7)!=0
        ?VenomBuffRawcodes.ElementAtOrDefault(1)??"Bssd"
        :VenomBuffRawcodes.FirstOrDefault()??"Bpoi";
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if(targets==TargetFlags.None)targets=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        if((targets&(TargetFlags.Alive|TargetFlags.Dead))==0)targets|=TargetFlags.Alive;
        if((targets&(TargetFlags.Vulnerable|TargetFlags.Invulnerable))==0)targets|=TargetFlags.Vulnerable;
        if((targets&(TargetFlags.Hero|TargetFlags.NonHero))==(TargetFlags.Hero|TargetFlags.NonHero))targets&=~(TargetFlags.Hero|TargetFlags.NonHero);
        return targets; } }
    public float MoveReduction=>MoveSpeedReduction;
    public float AttackReduction=>AttackSpeedReduction;
    public string PoisonBuffRawcode=>slowPoisonStacking&&(StackingType&7)!=0
        ?VenomBuffRawcodes.ElementAtOrDefault(1)??"Bssd"
        :VenomBuffRawcodes.FirstOrDefault()??"Bspo";
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;


    public void PrepareAttack(UnitLegacy target)
    {
        if(Level<=0||IsDisabled||Owner?.Alive!=true||Owner.World==null||target?.Alive!=true
            ||!target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true))return;
        bool illusion=Owner.IsIllusion;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.VenomSpear=true;
        execution.VenomDamage=illusion?0:DamagePerSecond;
        execution.VenomMovement=illusion?0:MoveSpeedReduction;
        execution.VenomAttack=illusion?0:AttackSpeedReduction;
        execution.VenomStacking=StackingType;
        execution.VenomDuration=NormalDuration;
        execution.VenomHeroDuration=HeroDuration;
        execution.VenomBuffId=AttackPoisonBuffRawcode;
        execution.VenomLevel=Math.Max(1,Level);
        execution.VenomTargets=AllowedTargets;
        execution.VenomObjects=objects;
        execution.VenomAbility=this;
        return;
    }
    public void ApplyVenomHit(UnitLegacy target,float damage,float movement,float attack,int stacking,
        float duration,float heroDuration,string buffId,int level,TargetFlags targets)
    {
        if(target?.Alive!=true||target.Removed
            ||!target.CanBeTargetedBy(Owner,targets,ignoreVisibility:true,useHeroSpellRules:true))return;
        float effective=target.UsesHeroSpellRules?heroDuration:duration;
        RuntimeVenomSpearBuff existing=null;
        IReadOnlyList<Ability> abilities=target.Abilities.Items;
        for(int index=0;index<abilities.Count;index++)
            if(abilities[index] is RuntimeVenomSpearBuff candidate&&candidate.Rawcode==buffId
                &&(candidate.StackingType&7)==(stacking&7))
            {existing=candidate;break;}
        if(existing!=null)
        {existing.Reapply(damage,movement,attack,effective,Owner,this);return;}
        var buff=new RuntimeVenomSpearBuff(damage,movement,attack,stacking);
        buff.BindBuffObjectData(buffId,objects?.GetBuff(buffId),level,Owner,this);
        buff.Duration=effective;buff.Permanent=effective<=0;target.AddAbility(buff);
    }
}

public struct Contribution
{
    public UnitLegacy Source;
    public float Damage,Movement,Attack;
    public int Expires;

    public Contribution(UnitLegacy source,float damage,float movement,float attack,int expires)
    {
        Source=source;
        Damage=damage;
        Movement=movement;
        Attack=attack;
        Expires=expires;
    }
}

public sealed class RuntimeVenomSpearBuff : Buff
{
    readonly float _damagePerSecond;
    readonly float _moveSpeedReduction;
    readonly float _attackSpeedReduction;
    readonly int _stackingType;
    public RuntimeVenomSpearBuff(float damagePerSecond,
    float moveSpeedReduction,float attackSpeedReduction,int stackingType)
    {
        _magic=false;
        _damagePerSecond=damagePerSecond;
        _moveSpeedReduction=moveSpeedReduction;
        _attackSpeedReduction=attackSpeedReduction;
        _stackingType=stackingType;
        _positive=false;
    }

    internal float InitialMovement=>_moveSpeedReduction;
    internal float InitialAttack=>_attackSpeedReduction;
    public override string Name=>ObjectData?.GetString("Bufftip","Envenomed Spears")??"Envenomed Spears";
    public float DamagePerSecond=>VenomSpearBuffSystem.DamagePerSecond(this);
    public int StackingType=>_stackingType;

    protected override void OnBuffAdd()=>VenomSpearBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>VenomSpearBuffSystem.OnBuffRemove(this);

    public void Reapply(float damage,float movement,float attack,float duration,UnitLegacy source,Ability ability)=>
        VenomSpearBuffSystem.Reapply(this,damage,movement,attack,duration,source,ability);

    internal void RefreshVenomSpearExpiration()=>RefreshExpiration();
}
