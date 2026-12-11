using System;
namespace ET.OpenWC3.Game;

// Blizzard timers are independent of owner control pause. Keep precise
// deadlines in addition to Buff's tick deadline used by UI/inspection.


public abstract class RuntimeBlizzardTimedBuff : Buff
{
    protected RuntimeBlizzardTimedBuff() {_magic=false; _spellStealable=false; }
    protected float Deadline;
    public float PreciseRemaining=>Permanent?0:MathF.Max(0,Deadline-Owner.World.Now);
    public override bool TickRunsWhilePaused=>true;
    public override bool AutoDispel=>false;
    protected override void OnBuffRemove() { }
    protected override void OnBuffAdd()=>Deadline=Owner.World.Now+Duration;
    public override void OnAdd(){base.OnAdd();RefreshExpiration(roundUp:true);}
    protected void Extend(float duration)
    {
        if(duration<=0){Permanent=true;Duration=0;Deadline=float.PositiveInfinity;RefreshExpiration();}
        else if(Permanent||duration>PreciseRemaining)
        {
            Permanent=false;Duration=duration;Deadline=Owner.World.Now+duration;RefreshExpiration(roundUp:true);
        }
    }
    protected void Expire()
    {
        if(!Permanent&&Owner.World.Now+1e-5f>=Deadline)Owner.RemoveAbility(this);
    }
}



sealed class RuntimeBlizzardDotBuff : RuntimeBlizzardTimedBuff
{
    readonly float rate;
    public RuntimeBlizzardDotBuff(float rate) { this.rate = rate; Rate = rate; _positive = false; }
    float _next;
    public float Rate {get;private set;}
    public override string Name=>ObjectData?.GetString("Bufftip","Blizzard")??"Blizzard";
    protected override void OnBuffAdd(){base.OnBuffAdd();_next=Owner.World.Now+.01f;}
    public void Refresh(float duration,float newRate,UnitLegacy caster,Ability ability)
    {
        // 514580: permanent old DOT wins; otherwise compare remaining energy.
        if(duration>0&&(Permanent||PreciseRemaining*Rate>duration*newRate))return;
        Rate=newRate;
        if(caster!=null){Caster=caster;SourceAbility=ability;}
        Extend(duration); // Do not reset the initial/periodic damage timer.
    }
    public override void OnTick(float dt)
    {
        while(_next<=Owner.World.Now+1e-5f&&(Permanent||_next<Deadline-1e-5f)
            &&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            _next+=1;
            if(Owner.State.Sleeping)continue;
            if(Rate<0)Owner.Heal(-Rate*(Owner.World.GameplayConfig).EtherealHealBonus);
            else Owner.TakeDamage(new DamageData
            {Source=Caster,Amount=Rate,AttackType=AttackType.Spells,DamageType=DamageType.Cold});
        }
        if(Owner.Abilities.Contains(this))Expire();
    }
}



sealed class RuntimeBlizzardMarkerBuff : RuntimeBlizzardTimedBuff
{
    readonly float damage;
    public RuntimeBlizzardMarkerBuff(float damage) { this.damage = damage; Damage = damage; _positive = true; }
    public float Damage {get;private set;}
    public override string Name=>"Blizzard wave marker";
    public void Refresh(float duration,float damage){Damage=damage;Extend(duration);}
    public override void OnTick(float dt)=>Expire();
}
