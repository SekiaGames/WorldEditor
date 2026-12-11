using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilitySoulBurn（ANso）：沉默、周期伤害与普攻伤害惩罚。</summary>


public sealed class RuntimeSoulBurnAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DamageAmount { get; private set; }
    public float DamagePeriod { get; private set; }
    public float DamagePenalty { get; private set; }
    public float MoveReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SoulBurnBuffRawcode { get; private set; }="";

    public void RefreshSoulBurnData()
    {
        int level=Math.Max(1,Level);
        DamageAmount=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        DamagePeriod=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,1));
        DamagePenalty=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        MoveReduction=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
        AttackSpeedReduction=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        SoulBurnBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshSoulBurnData();
    public override void OnLevelDown()=>RefreshSoulBurnData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        foreach(RuntimeSoulBurnBuff old in target.Abilities
                    .OfType<RuntimeSoulBurnBuff>().ToArray())
            target.RemoveAbility(old);
        var buff=new RuntimeSoulBurnBuff(DamageAmount,DamagePeriod,DamagePenalty,
            MoveReduction,AttackSpeedReduction);
        BuffTypeData data=objects?.GetBuff(SoulBurnBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(SoulBurnBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData("ANso",ObjectData,Math.Max(1,Level));
        buff.Caster=Owner;
        buff.SourceAbility=this;
        buff.Duration=target.IsHero?HeroDuration:NormalDuration;
        target.AddAbility(buff);
    }
    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}


public sealed class RuntimeSoulBurnBuff : Buff
{
    float _damageAmount;
    float _damagePeriod;
    float _damagePenalty;
    float _moveReduction;
    float _attackSpeedReduction;
    public RuntimeSoulBurnBuff(float damageAmount,float damagePeriod,
    float damagePenalty,float moveReduction=0,float attackSpeedReduction=0) { _damageAmount=damageAmount; _damagePeriod=damagePeriod; _damagePenalty=damagePenalty; _moveReduction=moveReduction; _attackSpeedReduction=attackSpeedReduction; _positive=false; }

    double _nextDamageAt,_damageEndsAt;
    float _appliedMove,_appliedAttack;
    public override string Name=>ObjectData?.GetString("Bufftip","Soul Burn")
        ??"Soul Burn";
    protected override void OnBuffAdd()
    {
        double start=Owner.World.Tick*(double)World.TickSeconds;
        // 5cb107 schedules the initial d01c1 after .01 seconds. Subsequent
        // 5d2590 events read DataB before submitting a full DataA Fire packet.
        _nextDamageAt=start+.01;
        _damageEndsAt=Permanent?double.PositiveInfinity:start+Math.Max(0,Duration);
        _appliedMove=Owner.MoveSpeedBase*_moveReduction;_appliedAttack=_attackSpeedReduction;
        Owner.SpeedBonus-=_appliedMove;Owner.AttackSpeedBonusPct-=_appliedAttack;
        Owner.AddState(StateModType.Silence);
    }
    public override void OnAdd()
    {
        base.OnAdd();
        RefreshExpiration(roundUp:true);
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_appliedMove;Owner.AttackSpeedBonusPct+=_appliedAttack;
        _appliedMove=_appliedAttack=0;
        Owner.RemoveState(StateModType.Silence);
    }
    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        if(damage.IsAttack)damage.DamageMultiplier*=Math.Max(0,1-_damagePenalty);
    }
    public override void OnTick(float dt)
    {
        double now=Owner.World.Tick*(double)World.TickSeconds;
        while(now+.000001>=_nextDamageAt&&_nextDamageAt<_damageEndsAt
            &&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            _nextDamageAt+=Math.Max(World.TickSeconds,_damagePeriod);
            if(_damageAmount>0)Owner.TakeDamage(new DamageData
            {
                Source=Caster?.Removed==true?null:Caster,Amount=_damageAmount,
                AttackType=AttackType.Spells,DamageType=DamageType.Fire,
            });
        }
        if(Owner.Alive)base.OnTick(dt);
    }
}
