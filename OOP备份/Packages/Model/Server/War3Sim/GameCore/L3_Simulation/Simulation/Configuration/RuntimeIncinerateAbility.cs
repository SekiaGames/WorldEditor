using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>ANic passive / ANia autocast: mark before attack damage, then delayed two-ring explosion.</summary>


public sealed class RuntimeIncinerateAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    UnitLegacy _prepaidTarget;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool SupportsAutoCast=>string.Equals(RuntimeAbilityNumbers.ResolveBaseCode(ObjectData),"ANia",StringComparison.OrdinalIgnoreCase);
    public override bool IsPassive=>!SupportsAutoCast;
    protected override bool EffectEventBeforePayment=>true;
    public override AbilityTargetMode TargetMode=>SupportsAutoCast?AbilityTargetMode.Unit:AbilityTargetMode.None;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>SupportsAutoCast&&target?.Alive==true
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)&&Owner.SelectWeapon(target).Present;
    public bool IsCastReady(UnitLegacy target)=>Owner.Attack?.CoolingDown!=true;
    public (float Point,float Recovery) PrepareCastTiming(UnitLegacy target)
    {
        var weapon=Owner.SelectWeapon(target);
        if(!weapon.Present)return (0,0);
        float speed=Owner.AttackSpeedFactor;
        float cooldown=MathF.Max(.02f,weapon.BaseCooldown/speed);
        float point=MathF.Min(weapon.DamagePoint/speed,cooldown-.01f);
        Owner.Attack?.CommitAttackCooldown(new(cooldown,point,cooldown-point));
        return (point,cooldown-point);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        var weapon=Owner.SelectWeapon(target);
        // 4eded0 -> 476f80(target,slot,1,0,0,0): generic cast already paid.
        _prepaidTarget=target;
        try
        {
            int rolled=weapon.Roll(Owner.World.Rng);
            if(weapon.WeaponType==WeaponType.Missile)
                War3ProjectileOps.Create(Owner.World,Owner,target,weapon,rolled);
            else if(Owner.TryGetAttackMissile(weapon,target,out var missile))
                War3ProjectileOps.Create(Owner.World,Owner,target,weapon,rolled,missile);
            else Owner.DeliverAttack(target,weapon,rolled);
        }
        finally{_prepaidTarget=null;}
    }
    public float DamageBonusPerStack { get; private set; }
    public float DeathDamage { get; private set; }
    public float DeathRadius { get; private set; }
    public float DeathOuterDamage { get; private set; }
    public float DeathOuterRadius { get; private set; }
    public float DeathDelay { get; private set; }
    public float BuffDuration { get; private set; }
    public float HeroBuffDuration { get; private set; }
    public string IncinerateBuffRawcode { get; private set; }="";
    public void RefreshIncinerateData()
    {
        int level=Math.Max(1,Level);
        float Read(string field)=>Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,field,level,0));
        DamageBonusPerStack=Read("DataA");DeathDamage=Read("DataB");DeathRadius=Read("DataC");
        DeathOuterDamage=Read("DataD");DeathOuterRadius=Read("DataE");DeathDelay=Read("DataF");
        BuffDuration=Read("Dur");HeroBuffDuration=Read("HeroDur");
        IncinerateBuffRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level);
        if(IncinerateBuffRawcode.Length>4)IncinerateBuffRawcode=IncinerateBuffRawcode[..4];
        if(IncinerateBuffRawcode.Length==0)IncinerateBuffRawcode="BNic";
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)_allowedTargets=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshIncinerateData();
    public override void OnLevelDown()=>RefreshIncinerateData();
    public void PrepareAttack(UnitLegacy target)
    {
        if(Level<1||IsDisabled||target?.Alive!=true||!target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true))return;
        bool prepaid=ReferenceEquals(_prepaidTarget,target);
        bool mark=!SupportsAutoCast||prepaid||(AutoCastActive&&CdRemaining<=0&&Owner.Mana>=ManaCost);
        if(mark&&SupportsAutoCast&&!prepaid)Owner.Mana-=ManaCost;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.Incinerate=true;
        execution.IncMark=mark;
        execution.IncIllusion=Owner.IsIllusion;
        execution.IncLevel=Level;
        execution.IncRawcode=IncinerateBuffRawcode;
        execution.IncTargets=_allowedTargets;
        execution.IncNormalDuration=BuffDuration;
        execution.IncHeroDuration=HeroBuffDuration;
        execution.IncStats=Snapshot();
        execution.IncAbility=this;
        return;
    }
    RuntimeIncinerateStats Snapshot()=>new(DamageBonusPerStack,DeathDamage,DeathRadius,
        DeathOuterDamage,DeathOuterRadius,DeathDelay);
    public void ApplyIncinerateHit(UnitLegacy target,UnitLegacy originalTarget,bool mark,bool illusion,
        int level,string rawcode,RuntimeIncinerateStats snapshot,TargetFlags targets,
        float normalDuration,float heroDuration)
    {
        if(target?.Alive!=true||!mark||target!=originalTarget)return;
        var buff=target.Abilities.OfType<RuntimeIncinerateBuff>().FirstOrDefault();
        int stacks=(buff?.Stacks??0)+(illusion?0:1);
        var stats=buff==null?snapshot:snapshot.Merge(buff.Stats);
        if(buff!=null)target.RemoveAbility(buff);
        buff=new RuntimeIncinerateBuff(stats,targets,stacks){Caster=Owner,SourceAbility=this};
        var data=objects?.GetBuff(rawcode);
        if(data!=null)buff.BindBuffObjectData(rawcode,data,level,Owner,this);
        else buff.BindObjectData(rawcode,ObjectData,level);
        float duration=target.IsHero?heroDuration:normalDuration;
        buff.ApplyDuration(duration,duration);target.AddAbility(buff);
    }
    // Compatibility for direct damage-hook probes; normal attacks use the per-shot context.
    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData damage)
    {
        if(!damage.IsAttack)return;
        bool prepaid=ReferenceEquals(_prepaidTarget,target);
        bool mark=!SupportsAutoCast||prepaid||(AutoCastActive&&CdRemaining<=0&&Owner.Mana>=ManaCost);
        if(mark&&SupportsAutoCast&&!prepaid)Owner.Mana-=ManaCost;
        if(mark)ApplyIncinerateHit(target,target,true,Owner.IsIllusion,Level,IncinerateBuffRawcode,
            Snapshot(),_allowedTargets,BuffDuration,HeroBuffDuration);
    }

}

public readonly struct RuntimeIncinerateStats
{
    public readonly float Bonus;
    public readonly float FullDamage;
    public readonly float FullRadius;
    public readonly float OuterDamage;
    public readonly float OuterRadius;
    public readonly float Delay;

    public RuntimeIncinerateStats(float Bonus, float FullDamage, float FullRadius,
        float OuterDamage, float OuterRadius, float Delay)
    {
        this.Bonus = Bonus;
        this.FullDamage = FullDamage;
        this.FullRadius = FullRadius;
        this.OuterDamage = OuterDamage;
        this.OuterRadius = OuterRadius;
        this.Delay = Delay;
    }

    // Native 5d5620 independently retains maxima, and the minimum delay (epsilon .001).
    static float Max(float old,float value)=>value>old&&value-old>=.001f?value:old;
    public RuntimeIncinerateStats Merge(RuntimeIncinerateStats old)=>new(
        Max(old.Bonus,Bonus),Max(old.FullDamage,FullDamage),Max(old.FullRadius,FullRadius),
        Max(old.OuterDamage,OuterDamage),Max(old.OuterRadius,OuterRadius),
        Delay<old.Delay&&old.Delay-Delay>=.001f?Delay:old.Delay);
}



public sealed class RuntimeIncinerateBuff : Buff
{
    RuntimeIncinerateStats _stats;
    TargetFlags _targets;
    int _stacks;
    public RuntimeIncinerateBuff(RuntimeIncinerateStats stats,TargetFlags targets,int stacks) { _stats=stats; _targets=targets; _stacks=stacks; _positive=false; }

    bool _consumed;
    public int Stacks=>_stacks;
    public RuntimeIncinerateStats Stats=>_stats;
    public override string Name=>ObjectData?.GetString("Bufftip","Incinerate")??"Incinerate";
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    public override void ModifyIncomingDamage(ref DamageData damage)
    {
        if(!damage.IsAttack||damage.Source==null)return;
        var abilities=damage.Source.Abilities.OfType<RuntimeIncinerateAbility>();
        var passive=abilities.FirstOrDefault(a=>!a.SupportsAutoCast);
        var arrow=abilities.FirstOrDefault(a=>a.SupportsAutoCast);
        if(passive==null&&arrow==null)return;
        if(passive!=null&&(passive.Level<1||passive.IsDisabled))return;
        if(arrow!=null&&(arrow.Level<1||arrow.IsDisabled))return;
        damage.BonusAmount+=_stats.Bonus*_stacks;
    }
    public override void OnDeath()
    {
        if(!_consumed&&!Owner.Hidden&&Owner.World!=null&&(Permanent||RemainingSeconds>0))
        {
            _consumed=true;
            // 5cd326..5cd347: ordinary rawcodes set unit+5c bit1000 before
            // testing the stack count. Even an illusion's zero-stack mark
            // forbids revival; uppercase hero rawcodes retain their state.
            if(Owner.TypeId.Length==0||Owner.TypeId[0]<'A'||Owner.TypeId[0]>'Z')
                Owner.Death.RevivalForbidden=true;
            if(_stacks>0)
            {
                if(_stats.Delay<=0)War3DelayedBlastOps.Apply(Owner.World,Owner.Pos,Caster,_stats,_targets);
                else War3DelayedBlastOps.Schedule(Owner.World,Owner.Pos,Caster,_stats,_targets);
            }
        }
        base.OnDeath();
    }
}
