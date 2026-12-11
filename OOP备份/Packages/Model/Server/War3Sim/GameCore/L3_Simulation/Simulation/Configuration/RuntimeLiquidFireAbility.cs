using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Aliq replaces eligible attacks with a launch-time Liquid Fire payload.</summary>


public sealed class RuntimeLiquidFireAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool IsPassive=>true;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public bool Eligible(UnitLegacy target)=>Owner?.World!=null&&target?.Alive==true
        &&!target.Removed&&target.IsBuilding&&!Owner.World.AreAllied(Owner,target)
        &&target.CanBeTargetedBy(Owner,ConfiguredTargets|TargetFlags.Ground|TargetFlags.Structure,useHeroSpellRules:true);

    public void PrepareAttack(UnitLegacy target)
    {
        if(Level<=0||IsDisabled||!Eligible(target))return;
        // 573180 retains the launch values on the missile. Illusions still
        // create the visual buff, but pass zero damage/slow and allow repair.
        bool illusion=Owner.IsIllusion;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.LiquidFire=true;
        execution.LfDamage=illusion?0:GetLevelFloat("DataA");
        execution.LfMoveSlow=illusion?0:GetLevelFloat("DataB");
        execution.LfAttackSlow=illusion?0:GetLevelFloat("DataC");
        execution.LfRepairAllowed=illusion||GetLevelFloat("DataD")!=0;
        execution.LfDuration=GetLevelFloat("Dur");
        execution.LfHeroDuration=GetLevelFloat("HeroDur");
        execution.LfBuffId=BuffRawcodes.FirstOrDefault()??"Bliq";
        execution.LfLevel=Math.Max(1,Level);
        execution.LfObjects=objects;
        execution.LfAbility=this;
        return;
    }
    public void ApplyLiquidFireHit(UnitLegacy target,float damage,float moveSlow,float attackSlow,
        bool repairAllowed,float duration,float heroDuration,string buffId,int level)
    {
        if(!Eligible(target))return;
        var existing=target.Abilities.OfType<RuntimeLiquidFireBuff>()
            .FirstOrDefault(buff=>buff.Rawcode==buffId);
        float effective=target.IsHero?heroDuration:duration;
        if(existing!=null)
        {
            existing.Reapply(damage,moveSlow,attackSlow,repairAllowed,effective,Owner,this);
            return;
        }
        var buff=new RuntimeLiquidFireBuff(damage,moveSlow,attackSlow,repairAllowed);
        buff.BindBuffObjectData(buffId,objects.GetBuff(buffId),level,Owner,this);
        buff.Duration=effective;buff.Permanent=effective<=0;
        target.AddAbility(buff);
    }
}

public sealed class RuntimeLiquidFireBuff : Buff
{
    float _damage;
    float _moveSlow;
    float _attackSlow;
    bool _repairAllowed;
    public RuntimeLiquidFireBuff(float damage,float moveSlow,float attackSlow,bool repairAllowed) {_physical=true;_magic=false; DamagePerSecond=_damage; RepairAllowed=_repairAllowed; _damage=damage; _moveSlow=moveSlow; _attackSlow=attackSlow; _repairAllowed=repairAllowed; _positive=false; }

    float _nextDamage=.01f;
    float _moveApplied,_attackApplied;
    bool _blocksRepair;
    public float DamagePerSecond { get; private set; }
    public bool RepairAllowed { get; private set; }
    public override string Name=>ObjectData?.GetString("Bufftip","Liquid Fire")??"Liquid Fire";
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd()=>ApplyModifiers(_moveSlow,_attackSlow);
    void ApplyModifiers(float movement,float attack)
    {
        Owner.SpeedBonus+=_moveApplied;Owner.AttackSpeedBonusPct+=_attackApplied;
        _moveApplied=Owner.MoveSpeedBase*movement;_attackApplied=attack;
        Owner.SpeedBonus-=_moveApplied;Owner.AttackSpeedBonusPct-=_attackApplied;
        if(!RepairAllowed&&!_blocksRepair)
        {Owner.State.Add(StateModType.RepairDisabled);_blocksRepair=true;}
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_moveApplied;Owner.AttackSpeedBonusPct+=_attackApplied;
        _moveApplied=0;_attackApplied=0;
        if(_blocksRepair){Owner.State.Remove(StateModType.RepairDisabled);_blocksRepair=false;}
    }
    public void Reapply(float _damage,float movement,float attack,bool allowRepair,float duration,UnitLegacy source,Ability ability)
    {
        // 580160 sets the allow-repair bit at creation; 58bae0 only clears it
        // on refresh. A later allow-repair hit cannot release an existing block.
        RepairAllowed&=allowRepair;
        ApplyModifiers(movement,attack);
        if(duration>0&&(Permanent||DamagePerSecond*RemainingSeconds>_damage*duration))return;
        DamagePerSecond=_damage;Caster=source;SourceAbility=ability;
        Duration=duration<=0?0:Math.Max(duration,RemainingSeconds);Permanent=duration<=0;
        RefreshExpiration();
        // Reapplication extends the life timer; it does not reset the DoT timer.
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!Owner.Abilities.Contains(this)||!Owner.Alive)return;
        _nextDamage-=dt;
        while(_nextDamage<=0&&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            _nextDamage+=1;
            if(DamagePerSecond>0)Owner.TakeDamage(new DamageData
            {Source=Caster,Amount=DamagePerSecond,AttackType=AttackType.Spells,DamageType=DamageType.Fire});
            else if(DamagePerSecond<0)Owner.Heal(-DamagePerSecond);
        }
    }
}
