using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Aven captures poison on the missile; DataD selects stacked attributes.</summary>


public class RuntimeVenomSpearAbility(War3ObjectData objects,bool slowPoisonStacking=false) : Ability
{
    public int AttackEffectPriority=>0x18; // CAbilitySlowPoison 543660.
    TargetFlags _allowedTargets;

    public override bool IsPassive=>true;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float DamagePerSecond { get; internal set; }
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public int StackingType { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public IReadOnlyList<string> VenomBuffRawcodes { get; private set; }=[];
    public string AttackPoisonBuffRawcode=>slowPoisonStacking&&(StackingType&7)!=0
        ?VenomBuffRawcodes.ElementAtOrDefault(1)??"Bssd"
        :VenomBuffRawcodes.FirstOrDefault()??"Bpoi";
    public TargetFlags AllowedTargets=>_allowedTargets;
    public float MoveReduction=>MoveSpeedReduction;
    public float AttackReduction=>AttackSpeedReduction;
    public string PoisonBuffRawcode=>slowPoisonStacking&&(StackingType&7)!=0
        ?VenomBuffRawcodes.ElementAtOrDefault(1)??"Bssd"
        :VenomBuffRawcodes.FirstOrDefault()??"Bspo";
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    public void RefreshVenomSpearData()
    {
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        StackingType=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataD",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        VenomBuffRawcodes=RuntimeAbilityNumbers.ReadString(
                ObjectData,"BuffID",level)
            .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries
                |StringSplitOptions.TrimEntries)
            .Where(value=>value.Length>=4).Select(value=>value[..4])
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
            _allowedTargets|=TargetFlags.Alive;
        if((_allowedTargets&(TargetFlags.Vulnerable|TargetFlags.Invulnerable))==0)
            _allowedTargets|=TargetFlags.Vulnerable;
        if((_allowedTargets&(TargetFlags.Hero|TargetFlags.NonHero))
            ==(TargetFlags.Hero|TargetFlags.NonHero))
            _allowedTargets&=~(TargetFlags.Hero|TargetFlags.NonHero);
    }

    public override void OnLevelUp()=>RefreshVenomSpearData();
    public override void OnLevelDown()=>RefreshVenomSpearData();

    public void PrepareAttack(UnitLegacy target)
    {
        if(Level<=0||IsDisabled||Owner?.Alive!=true||Owner.World==null||target?.Alive!=true
            ||!target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true))return;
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
        execution.VenomTargets=_allowedTargets;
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
