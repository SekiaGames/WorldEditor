using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityDoom（ANdo）：不可自动驱散的沉默、周期伤害和死亡召唤。</summary>


public sealed class RuntimeDoomAbility : Ability
{
    internal War3ObjectData Objects=>objects;
    readonly War3ObjectData objects;
    public RuntimeDoomAbility(War3ObjectData objects) { this.objects = objects;  }
    internal TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets:TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DamagePerSecond=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float SummonedUnitDuration=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public int MaximumCreepLevel=>Math.Max(0,GetLevelInt("DataD",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string SummonedUnitRawcode=>TrimRawcode(GetLevelString("UnitID",0));
    public int SummonCount { get { string rawcode=SummonedUnitRawcode;
        return string.IsNullOrWhiteSpace(rawcode)?0:Math.Max(0,(int)GetLevelFloat("DataB",0,0)); } }
    public string DoomBuffRawcode=>TrimRawcode(GetLevelString("BuffID",0));

    static string TrimRawcode(string value)=>
        value?.Length>4?value[..4]:value??"";
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true
        &&!target.IsHero
        &&(target.PlayerId is >=0 and <12||MaximumCreepLevel<=0
            ||target.TypeLevel<=MaximumCreepLevel)
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>DoomAbilitySystem.OnEffect(this,target,point);

}


public sealed class RuntimeDoomBuff : Buff
{
    readonly War3ObjectData _objects;
    internal readonly float _damagePerSecond;
    readonly int _summonCount;
    readonly string _summonedUnitRawcode;
    readonly float _summonedUnitDuration;
    readonly int? _summonPlayerOverride;
    readonly int? _summonTeamOverride;
    public RuntimeDoomBuff(War3ObjectData objects,float damagePerSecond,
    int summonCount,string summonedUnitRawcode,float summonedUnitDuration,
    int? summonPlayer=null,int? summonTeam=null) { _objects=objects; _damagePerSecond=damagePerSecond; _summonCount=summonCount; _summonedUnitRawcode=summonedUnitRawcode; _summonedUnitDuration=summonedUnitDuration; _summonPlayerOverride=summonPlayer; _summonTeamOverride=summonTeam; _magic=false; }

    internal War3ObjectData Objects=>_objects;
    internal float DamagePerSecond=>_damagePerSecond;
    internal int SummonCount=>_summonCount;
    internal string SummonedUnitRawcode=>_summonedUnitRawcode;
    internal float SummonedUnitDuration=>_summonedUnitDuration;
    internal int? SummonPlayerOverride=>_summonPlayerOverride;
    internal int? SummonTeamOverride=>_summonTeamOverride;
    public override bool AutoDispel=>false;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Doom")??"Doom";
    protected override void OnBuffAdd()=>DoomBuffSystem.OnBuffAdd(this);
    public override void OnAdd()
    {
        base.OnAdd();
        DoomBuffSystem.OnAdd(this);
    }
    protected override void OnBuffRemove()=>DoomBuffSystem.OnBuffRemove(this);
    public override void OnDeath()
    {
        DoomBuffSystem.OnDeath(this);
        base.OnDeath();
    }
    internal void RefreshDoomExpiration()=>RefreshExpiration(roundUp:true);
}
