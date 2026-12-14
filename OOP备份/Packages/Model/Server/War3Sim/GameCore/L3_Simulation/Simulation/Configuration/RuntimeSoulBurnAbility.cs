using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilitySoulBurn（ANso）：沉默、周期伤害与普攻伤害惩罚。</summary>


public sealed class RuntimeSoulBurnAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DamageAmount=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float DamagePeriod=>Math.Max(World.TickSeconds,GetLevelFloat("DataB",0,1));
    public float DamagePenalty=>GetLevelFloat("DataC",0,0);
    public float MoveReduction=>GetLevelFloat("DataD",0,0);
    public float AttackSpeedReduction=>GetLevelFloat("DataE",0,0);
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string SoulBurnBuffRawcode=>Normalize(GetLevelString("BuffID",0));
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if((targets&TargetRules.Relations)==0)targets|=TargetFlags.Enemy;
        if((targets&TargetRules.Shapes)==0)targets|=TargetFlags.Ground|TargetFlags.Air;
        return targets|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>SoulBurnAbilitySystem.OnEffect(this,target,point);

    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}


public sealed class RuntimeSoulBurnBuff : Buff
{
    readonly float _damageAmount;
    readonly float _damagePeriod;
    readonly float _damagePenalty;
    readonly float _moveReduction;
    readonly float _attackSpeedReduction;
    public RuntimeSoulBurnBuff(float damageAmount,float damagePeriod,
    float damagePenalty,float moveReduction=0,float attackSpeedReduction=0)
    {
        _damageAmount=damageAmount;
        _damagePeriod=damagePeriod;
        _damagePenalty=damagePenalty;
        _moveReduction=moveReduction;
        _attackSpeedReduction=attackSpeedReduction;
        _positive=false;
    }

    internal float DamageAmount=>_damageAmount;
    internal float DamagePeriod=>_damagePeriod;
    internal float MoveReduction=>_moveReduction;
    internal float AttackSpeedReduction=>_attackSpeedReduction;

    public override string Name=>ObjectData?.GetString("Bufftip","Soul Burn")
        ??"Soul Burn";
    protected override void OnBuffAdd()=>SoulBurnBuffSystem.OnBuffAdd(this);
    public override void OnAdd()
    {
        base.OnAdd();
        RefreshExpiration(roundUp:true);
    }
    protected override void OnBuffRemove()=>SoulBurnBuffSystem.OnBuffRemove(this);
    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        if(damage.IsAttack)damage.DamageMultiplier*=Math.Max(0,1-_damagePenalty);
    }
}
