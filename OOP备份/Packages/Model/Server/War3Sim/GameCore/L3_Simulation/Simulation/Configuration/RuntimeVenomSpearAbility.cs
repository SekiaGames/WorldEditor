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
    public float DamagePerSecond { get; private set; }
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

public sealed class RuntimeVenomSpearBuff : Buff
{
    float _damagePerSecond;
    float _moveSpeedReduction;
    float _attackSpeedReduction;
    int _stackingType;
    public RuntimeVenomSpearBuff(float damagePerSecond,
    float moveSpeedReduction,float attackSpeedReduction,int stackingType) {_magic=false;  _movement=_moveSpeedReduction; _attack=_attackSpeedReduction; DamagePerSecond=_damagePerSecond; _damagePerSecond=damagePerSecond; _moveSpeedReduction=moveSpeedReduction; _attackSpeedReduction=attackSpeedReduction; _stackingType=stackingType; _positive=false; }


struct Contribution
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
    List<Contribution> _sources=[];
    float _movement,_attack;
    float _appliedMove,_appliedAttack;
    float _damageTimer=.01f;
    public override string Name=>ObjectData?.GetString("Bufftip","Envenomed Spears")??"Envenomed Spears";
    public float DamagePerSecond { get; private set; }
    public int StackingType=>_stackingType;
    int Expiration(float duration)=>duration<=0?int.MaxValue:
        Owner.World.Tick+(int)(duration/World.TickSeconds);
    protected override void OnBuffAdd()
    {
        if((_stackingType&7)!=0)
        {
            _sources.Add(new(Caster,DamagePerSecond,_movement,_attack,
                Expiration(Permanent?0:Duration)));
            // StackDoT is permanent; independent StackInfo lifetimes remove contributions.
            Permanent=true;
        }
        ApplyModifiers();
    }
    void ApplyModifiers()
    {
        Owner.SpeedBonus+=_appliedMove;Owner.AttackSpeedBonusPct+=_appliedAttack;
        _appliedMove=Owner.MoveSpeedBase*_movement;_appliedAttack=_attack;
        Owner.SpeedBonus-=_appliedMove;Owner.AttackSpeedBonusPct-=_appliedAttack;
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_appliedMove;Owner.AttackSpeedBonusPct+=_appliedAttack;
        _appliedMove=0;_appliedAttack=0;_sources.Clear();
    }
    public void Reapply(float damage,float movement,float attack,float duration,UnitLegacy source,Ability ability)
    {
        if((_stackingType&7)!=0)
        {
            int existingIndex=_sources.FindIndex(entry=>ReferenceEquals(entry.Source,source));
            if(existingIndex>=0)
            {
                Contribution existing=_sources[existingIndex];
                existing.Expires=Math.Max(existing.Expires,Expiration(duration));
                _sources[existingIndex]=existing;
                return; // 5283a0 only refreshes that source's StackInfo lifetime.
            }
            _sources.Add(new(source,damage,movement,attack,Expiration(duration)));
            if((_stackingType&1)!=0)DamagePerSecond+=damage;
            if((_stackingType&2)!=0)_movement+=movement;
            if((_stackingType&4)!=0)_attack+=attack;
            Caster=source;SourceAbility=ability;ApplyModifiers();return;
        }
        _movement=movement;_attack=attack;ApplyModifiers();
        // 514580 chooses the larger remaining total damage, preserving the DoT clock.
        if(duration>0&&(Permanent||DamagePerSecond*RemainingSeconds>damage*duration))return;
        DamagePerSecond=damage;Caster=source;SourceAbility=ability;
        Duration=duration<=0?0:Math.Max(duration,RemainingSeconds);Permanent=duration<=0;
        RefreshExpiration();
    }
    public override void OnTick(float dt)
    {
        if((_stackingType&7)!=0)
        {
            bool changed=false;
            for(int i=_sources.Count-1;i>=0;i--)
            {
                var entry=_sources[i];if(entry.Expires>Owner.World.Tick)continue;
                if((_stackingType&1)!=0)DamagePerSecond-=entry.Damage;
                if((_stackingType&2)!=0)_movement-=entry.Movement;
                if((_stackingType&4)!=0)_attack-=entry.Attack;
                _sources.RemoveAt(i);changed=true;
            }
            if(_sources.Count==0){Owner.RemoveAbility(this);return;}
            if(changed)ApplyModifiers();
        }
        base.OnTick(dt);
        if(!Owner.Abilities.Contains(this)||!Owner.Alive)return;
        _damageTimer-=dt;
        while(_damageTimer<=0&&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            _damageTimer+=1;
            if(DamagePerSecond>0)Owner.TakeDamage(new DamageData
            {Source=Caster,Amount=DamagePerSecond,AttackType=AttackType.Spells,DamageType=DamageType.Universal});
        }
    }
}
