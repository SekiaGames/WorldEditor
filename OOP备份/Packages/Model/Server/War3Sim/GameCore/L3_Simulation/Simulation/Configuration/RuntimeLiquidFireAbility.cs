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
    readonly float initialMoveSlow;
    readonly float initialAttackSlow;
    public RuntimeLiquidFireBuff(float damage,float moveSlow,float attackSlow,bool repairAllowed) {_physical=true;_magic=false;initialMoveSlow=moveSlow;initialAttackSlow=attackSlow;_positive=false;}

    internal float InitialMoveSlow=>initialMoveSlow;
    internal float InitialAttackSlow=>initialAttackSlow;
    public float DamagePerSecond=>LiquidFireBuffSystem.DamagePerSecond(this);
    public override string Name=>ObjectData?.GetString("Bufftip","Liquid Fire")??"Liquid Fire";
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd()=>LiquidFireBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>LiquidFireBuffSystem.OnBuffRemove(this);
    public void Reapply(float damage,float movement,float attack,bool allowRepair,float duration,UnitLegacy source,Ability ability)=>
        LiquidFireBuffSystem.Reapply(this,damage,movement,attack,allowRepair,duration,source,ability);
    internal void RefreshLiquidFireExpiration()=>RefreshExpiration();
}
