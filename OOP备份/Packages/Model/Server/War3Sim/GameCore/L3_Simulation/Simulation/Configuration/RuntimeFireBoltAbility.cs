using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityFireBolt（ANfb）：投射物命中造成 DataA 伤害和限时眩晕。</summary>


public sealed class RuntimeFireBoltAbility : Ability
{
    internal War3ObjectData Objects=>objects;
    readonly War3ObjectData objects;
    internal TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets:TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    // CAbilityFireBolt's native order getter is 852231 (firebolt).
    public RuntimeFireBoltAbility(War3ObjectData objects)
    {this.objects=objects;OrderId="firebolt";}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float Damage=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string StunBuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>FireBoltAbilitySystem.OnEffect(this,target,point);

    internal void Impact(World world,UnitLegacy target,float damage,float duration,int level,string buffRawcode)
    {
        if(target?.Alive!=true)return;
        if(damage>0)target.TakeDamage(new DamageData
        {
            Source=Owner,
            Amount=damage,
            AttackType=AttackType.Spells,
            // CAbilityFireBolt +42C = 56D490: 1<<8 (Fire).
            DamageType=DamageType.Fire,
        });
        if(!target.Alive)return;
        // 56B690 queries BPSE independent of the authored BuffID. Existing
        // Pause is refreshed; a zero duration still calls its initializer.
        var existing=target.Abilities.OfType<StunBuff>()
            .FirstOrDefault(buff=>buff.NativeClassId=="BPSE");
        if(existing!=null)
        {
            existing.Caster=Owner;existing.SourceAbility=this;
            existing.RefreshDuration(duration);
            return;
        }
        var stun=new StunBuff(duration){NativeClassId="BPSE",Permanent=duration<=0};
        BuffTypeData data=objects?.GetBuff(buffRawcode);
        if(data!=null)stun.BindBuffObjectData(buffRawcode,data,
            level,Owner,this);
        else stun.BindObjectData(buffRawcode,ObjectData,level);
        stun.Duration=duration;
        target.AddAbility(stun);
    }
}
