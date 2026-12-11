using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Poison Arrows（AEpa）：自动或手动单发箭矢保存 DataA 附伤与附毒请求；
/// 命中附加 DataB 持续毒伤及 DataC/DataD 速度减益。
/// </summary>


public sealed class RuntimePoisonArrowsAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    UnitLegacy _prepaidTarget;
    public int AttackEffectPriority=>_prepaidTarget!=null?0xb:0x18;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float ImpactDamage { get; private set; }
    public float DamagePerSecond { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public int StackingType { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string PoisonBuffRawcode { get; private set; }="";

    public void RefreshPoisonArrowsData()
    {
        int level=Math.Max(1,Level);
        ImpactDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        StackingType=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataE",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        PoisonBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(PoisonBuffRawcode.Length>4)
            PoisonBuffRawcode=PoisonBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level))
            |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshPoisonArrowsData();
    public override void OnLevelDown()=>RefreshPoisonArrowsData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&Owner?.SelectWeapon(target)!=null
            &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public bool IsCastReady(UnitLegacy target)=>Owner.Attack?.CoolingDown!=true;
    public (float Point,float Recovery) PrepareCastTiming(UnitLegacy target)
    {
        var weapon=Owner.SelectWeapon(target);if(!weapon.Present)return (0,0);
        float speed=Owner.AttackSpeedFactor,cooldown=MathF.Max(.02f,weapon.BaseCooldown/speed);
        float point=MathF.Min(weapon.DamagePoint/speed,cooldown-.01f);
        Owner.Attack?.CommitAttackCooldown(new(cooldown,point,cooldown-point));
        return(point,cooldown-point);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;var weapon=Owner.SelectWeapon(target);if(!weapon.Present)return;
        // Manual descriptor flags=4 uses normal cast payment. +424=4eded0
        // submits a weapon packet with bit80, skipping the release commit.
        _prepaidTarget=target;
        try
        {
            int rolled=weapon.Roll(Owner.World.Rng);
            if(weapon.WeaponType==WeaponType.Missile)War3ProjectileOps.Create(Owner.World,Owner,target,weapon,rolled);
            else if(Owner.TryGetAttackMissile(weapon,target,out var profile))War3ProjectileOps.Create(Owner.World,Owner,target,weapon,rolled,profile);
            else Owner.DeliverAttack(target,weapon,rolled);
        }
        finally{_prepaidTarget=null;}
    }
    public void PrepareAttack(UnitLegacy target)
    {
        bool prepaid=ReferenceEquals(_prepaidTarget,target)&&target!=null;
        if(Owner?.World==null||Level<=0||IsDisabled||IsTechTreeLocked
            ||!CheckTarget(target,target?.Pos??default)||!CheckConfiguredTarget(target)
            ||!prepaid&&(!AutoCastActive||!CheckCanUse(target,target?.Pos??default)))return;
        if(!prepaid)Owner.Mana-=ManaCost;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.PoisonArrow=true;
        execution.PoisonArrowBonus=ImpactDamage;
        execution.PoisonArrowAbility=this;
        return;
    }

    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData d)
    {
        // Normal weapon attacks capture this modifier at release and skip the
        // mutable impact-time hook. Direct callers use the same payment gate.
        if(d.IsAttack&&target!=null)PrepareAttack(target);
    }

    public void ApplyPoison(UnitLegacy target)
    {
        foreach(RuntimePoisonArrowsBuff existing in target.Abilities
                    .OfType<RuntimePoisonArrowsBuff>()
                    .Where(buff=>buff.Rawcode.Equals(PoisonBuffRawcode,
                        StringComparison.OrdinalIgnoreCase)).ToArray())
            target.RemoveAbility(existing);
        var buff=new RuntimePoisonArrowsBuff(DamagePerSecond,
            MoveSpeedReduction,AttackSpeedReduction);
        BuffTypeData data=objects?.GetBuff(PoisonBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(PoisonBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(PoisonBuffRawcode,ObjectData,
            Math.Max(1,Level));
        buff.Duration=target.IsHero?HeroDuration:NormalDuration;
        target.AddAbility(buff);
    }
}


public sealed class RuntimePoisonArrowsBuff
    : Buff
{
    float _damagePerSecond;
    float _moveSpeedReduction;
    float _attackSpeedReduction;
    public RuntimePoisonArrowsBuff(
    float damagePerSecond,float moveSpeedReduction,float attackSpeedReduction) { _damagePerSecond=damagePerSecond; _moveSpeedReduction=moveSpeedReduction; _attackSpeedReduction=attackSpeedReduction; _positive=false; }

    float _appliedMove;
    float _appliedAttack;
    float _damageTimer=1f;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Poison")??"Poison";
    public float DamagePerSecond=>_damagePerSecond;

    protected override void OnBuffAdd()
    {
        _appliedMove=Owner.MoveSpeedBase*_moveSpeedReduction;
        _appliedAttack=_attackSpeedReduction;
        Owner.SpeedBonus-=_appliedMove;
        Owner.AttackSpeedBonusPct-=_appliedAttack;
    }

    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_appliedMove;
        Owner.AttackSpeedBonusPct+=_appliedAttack;
        _appliedMove=0;
        _appliedAttack=0;
    }

    public override void OnTick(float dt)
    {
        _damageTimer-=dt;
        if(_damageTimer<=0&&Owner.Alive)
        {
            _damageTimer+=1f;
            if(_damagePerSecond>0)Owner.TakeDamage(new DamageData
            {
                Source=Caster,
                Amount=_damagePerSecond,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Magic,
            });
        }
        if(Owner.Alive)base.OnTick(dt);
    }
}
