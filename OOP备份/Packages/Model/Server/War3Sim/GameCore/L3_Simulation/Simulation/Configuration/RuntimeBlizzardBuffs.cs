using System;
namespace ET.OpenWC3.Game;



public abstract class RuntimeBlizzardTimedBuff : Buff
{
    internal void ApplyOnAdd()
    {
        RefreshExpiration(roundUp:true);
    }

    protected RuntimeBlizzardTimedBuff() {_magic=false; _spellStealable=false; }
    protected float Deadline;
    public float PreciseRemaining=>Permanent?0:MathF.Max(0,Deadline-Owner.World.Now);
    public override bool TickRunsWhilePaused=>true;
    public override bool AutoDispel=>false;
    protected override void OnBuffRemove() { }
    protected override void OnBuffAdd()=>Deadline=Owner.World.Now+Duration;

    protected void Extend(float duration)
    {
        if(duration<=0){Permanent=true;Duration=0;Deadline=float.PositiveInfinity;RefreshExpiration();}
        else if(Permanent||duration>PreciseRemaining)
        {
            Permanent=false;Duration=duration;Deadline=Owner.World.Now+duration;RefreshExpiration(roundUp:true);
        }
    }
    internal void Expire()
    {
        if(!Permanent&&Owner.World.Now+1e-5f>=Deadline)Owner.RemoveAbility(this);
    }
}



sealed class RuntimeBlizzardDotBuff : RuntimeBlizzardTimedBuff
{
    readonly float initialRate;
    public RuntimeBlizzardDotBuff(float rate) { initialRate = rate; _positive = false; }
    internal float InitialRate => initialRate;
    internal void ExtendBlizzardDuration(float duration)=>Extend(duration);
    internal float DeadlineValue { get => Deadline; set => Deadline = value; }
    public override string Name=>ObjectData?.GetString("Bufftip","Blizzard")??"Blizzard";
    protected override void OnBuffAdd(){base.OnBuffAdd();BlizzardDotBuffSystem.OnBuffAdd(this);}
    protected override void OnBuffRemove()=>BlizzardDotBuffSystem.OnBuffRemove(this);
    public void Refresh(float duration,float newRate,UnitLegacy caster,Ability ability)=>
        BlizzardDotBuffSystem.Refresh(this,duration,newRate,caster,ability);
}



sealed class RuntimeBlizzardMarkerBuff : RuntimeBlizzardTimedBuff
{
    readonly float damage;
    public RuntimeBlizzardMarkerBuff(float damage) { this.damage = damage; Damage = damage; _positive = true; }
    public float Damage {get;private set;}
    public override string Name=>"Blizzard wave marker";
    public void Refresh(float duration,float damage){Damage=damage;Extend(duration);}
}
