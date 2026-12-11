using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// 死亡缠绕（AUdc）：DataA 是友军亡灵治疗量；对敌方活体造成其一半伤害。
/// </summary>


public sealed class RuntimeDeathCoilAbility : Ability
{
    TargetFlags _allowedTargets;

    public RuntimeDeathCoilAbility() { ChecksSpellBlockOnImpact = true; }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float HealAmount { get; private set; }

    public void RefreshDeathCoilData()
    {
        int level=Math.Max(1,Level);
        HealAmount=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
    }

    public override void OnLevelUp()=>RefreshDeathCoilData();
    public override void OnLevelDown()=>RefreshDeathCoilData();

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
    {
        return Owner?.World!=null&&DualEffectTargetRules.Matches(Owner,target,
            HasConfiguredTargets?ConfiguredTargets:_allowedTargets!=TargetFlags.None?_allowedTargets
                :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Organic|TargetFlags.NotSelf
                    |TargetFlags.Vulnerable|TargetFlags.Invulnerable,deathCoil:true,ability:this);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point)||HealAmount<=0)return;
        UnitLegacy source=Owner;
        bool healing=DualEffectTargetRules.Effect(source,target,deathCoil:true)==1;
        // 5b74b0 stores a signed amount before creating the missile. Arrival
        // reads that value; skill levels and alliances are not consulted again.
        float amount=healing?ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(HealAmount,
                target.Ethereal?source.World.GameplayConfigOrNull?.EtherealHealBonus??1f:1f)
            :ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(HealAmount,2f);
        War3AbilityMissileOps.Create(source.World, source,target,MissileArt,
            MissileSpeed>0?MissileSpeed:1100f,MissileArc,(world,victim)=>Impact(source,victim,healing,amount),
            homing:MissileHoming);
    }

    void Impact(UnitLegacy source,UnitLegacy target,bool healing,float amount)
    {
        if(target?.Alive!=true||target.Removed)return;
        // 5b3940 rechecks 46e2a0's spell-block list at arrival. Target masks,
        // skill level and effect classification are not re-evaluated here.
        if(Ability.TryBlockIncomingSpell(target,this,target.Abilities.Snapshot()))return;
        if(healing)target.Heal(amount);
        else target.TakeDamage(new DamageData
        {
            Source=source,
            Amount=amount,
            AttackType=AttackType.Spells,
            DamageType=DamageType.Death, // Native missile +38 = 0x40000, not Divine.
            NotifyInvulnerableSpellHit=true,
        });
    }
}

/// <summary>死亡契约（AUdp）：牺牲目标，DataA/B转换资源，DataC/D选择绝对值。</summary>


public sealed class RuntimeDeathPactAbility : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float LifeConversionFactor { get; private set; }
    public float ManaConversionFactor { get; private set; }
    public bool AbsoluteManaConversion { get; private set; }
    public bool AbsoluteLifeConversion { get; private set; }
    public bool KeepTarget { get; private set; }

    public void RefreshDeathPactData()
    {
        int level=Math.Max(1,Level);
        LifeConversionFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        ManaConversionFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        AbsoluteManaConversion=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0)!=0;
        AbsoluteLifeConversion=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0)!=0;
        KeepTarget=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0)!=0;
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
    }
    public override void OnLevelUp()=>RefreshDeathPactData();
    public override void OnLevelDown()=>RefreshDeathPactData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>HasResourceNeed(Owner,
        ManaConversionFactor,LifeConversionFactor,KeepTarget)&&base.CheckCanUse(target,point);
    internal static bool HasResourceNeed(UnitLegacy owner,float manaFactor,float lifeFactor,bool keep)
    {
        if(owner==null)return false;
        bool mana=manaFactor!=0,life=lifeFactor!=0;
        // Whole native 5ac540 tests exact maximum equality before payment.
        if(!keep&&mana&&!life&&owner.Mana==owner.MaxMana)return false;
        if(!keep&&life&&!mana&&owner.Life==owner.MaxLife)return false;
        return !(mana&&life&&owner.Mana==owner.MaxMana&&owner.Life==owner.MaxLife);
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        Owner?.World!=null&&target?.Alive==true&&!target.Removed
        &&!ReferenceEquals(target,Owner)&&!target.IsHero
        // Death Pact +42c (5dc6f0) enables 5aca50's mandatory undead gate
        // (CUnit +248 bit 2) before the configurable target-mask check.
        &&target.Is(Classification.Undead)
        &&Owner.World.AreAllied(Owner,target)
        &&(_allowedTargets==TargetFlags.None
            ||target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true));
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        ApplyConversion(Owner,target,ManaConversionFactor,LifeConversionFactor,
            AbsoluteManaConversion,AbsoluteLifeConversion,KeepTarget);
    }
    internal static void ApplyConversion(UnitLegacy owner,UnitLegacy target,float manaFactor,float lifeFactor,
        bool absoluteMana,bool absoluteLife,bool keepTarget)
    {
        float life=Math.Max(0,target.Life);
        bool illusion=target.IsIllusion;
        float mana=absoluteMana?manaFactor
            :ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(life,manaFactor);
        float healing=absoluteLife?lifeFactor
            :ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(life,lifeFactor);
        if(keepTarget)
        {
            if(illusion)return;
            // 5b6fe0 invokes the same life-property delta callback twice.
            // +128 returns signed new-minus-old; do not turn it into a gain.
            healing=ChangeLife(target,-Math.Abs(healing),owner);
            mana=ChangeLife(target,-Math.Abs(mana),owner);
        }
        else
        {
            // 5b6fe0 sets +5c bit 1000 before the target's death callback.
            target.Death.RevivalForbidden=true;
            target.Death.Die(owner);
        }
        // Original 5b6fe0 kills the target, then excludes illusions from resource
        // transfer. Its DataB conversion uses truncating native multiplication.
        if(!illusion)
        {
            if(mana!=0)owner.Mana=Math.Clamp(ET.StandalonePathing.Core.NativeSoftFloat.Add(owner.Mana,mana),0,owner.MaxMana);
            if(healing!=0)ChangeLife(owner,healing,owner);
        }
    }

    static float ChangeLife(UnitLegacy unit,float delta,UnitLegacy source)
    {
        float before=unit.Life;
        unit.Life=Math.Clamp(ET.StandalonePathing.Core.NativeSoftFloat.Add(before,delta),0,unit.MaxLife);
        float change=ET.StandalonePathing.Core.NativeSoftFloat.Add(unit.Life,-before);
        if(unit.Life<=0&&unit.Alive)unit.Death.Die(source);
        return change;
    }
}

/// <summary>黑暗仪式（AUdr）：按目标字段选择牺牲单位，DataA–E控制资源转换。</summary>


public sealed class RuntimeDarkRitualAbility : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float ManaConversionFactor { get; private set; }
    public float LifeConversionFactor { get; private set; }
    public bool AbsoluteManaConversion { get; private set; }
    public bool AbsoluteLifeConversion { get; private set; }
    public bool KeepTarget { get; private set; }

    public void RefreshDarkRitualData()
    {
        int level=Math.Max(1,Level);
        ManaConversionFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        LifeConversionFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        AbsoluteManaConversion=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0)!=0;
        AbsoluteLifeConversion=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0)!=0;
        KeepTarget=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0)!=0;
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
    }
    public override void OnLevelUp()=>RefreshDarkRitualData();
    public override void OnLevelDown()=>RefreshDarkRitualData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>RuntimeDeathPactAbility.HasResourceNeed(Owner,
        ManaConversionFactor,LifeConversionFactor,KeepTarget)&&base.CheckCanUse(target,point);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        Owner?.World!=null&&target?.Alive==true&&!target.Removed
        &&!ReferenceEquals(target,Owner)&&!target.IsHero
        // Shares Death Pact's native 5aca50 / +42c undead admission gate.
        &&target.Is(Classification.Undead)
        &&Owner.World.AreAllied(Owner,target)
        &&(_allowedTargets==TargetFlags.None
            ||target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true));
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        RuntimeDeathPactAbility.ApplyConversion(Owner,target,ManaConversionFactor,LifeConversionFactor,
            AbsoluteManaConversion,AbsoluteLifeConversion,KeepTarget);
    }
}

/// <summary>
/// 穿刺（AUim）：DataA/DataB 控制波长和传播时间，DataC 为伤害，
/// DataD 是抛空时间；Dur/HeroDur 是普通单位与英雄的眩晕时间。

/// </summary>

public sealed class RuntimeImpaleAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public float WaveDistance { get; private set; }
    public float WaveDuration { get; private set; }
    public float WaveRadius=>Math.Max(0,ConfiguredAreaOfEffect)*.5f;
    public float Damage { get; private set; }
    public float AirTime { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string StunBuffRawcode { get; private set; }="";

    public void RefreshImpaleData()
    {
        int level=Math.Max(1,Level);
        WaveDistance=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        WaveDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        Damage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        AirTime=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        StunBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(StunBuffRawcode.Length>4)StunBuffRawcode=StunBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Enemy
                |TargetFlags.Alive|TargetFlags.Vulnerable|TargetFlags.Organic;
    }

    public override void OnLevelUp()=>RefreshImpaleData();
    public override void OnLevelDown()=>RefreshImpaleData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null||WaveDistance<=0)return;
        Vec2 direction=point-Owner.Pos;
        if(direction.Length<=.001f)
            direction=new Vec2(MathF.Cos(Owner.Facing),MathF.Sin(Owner.Facing));
        else direction=direction.Normalized;

        Vec2 origin=Owner.Pos;
        float radius=WaveRadius;
        float speed=WaveDuration>.001f?WaveDistance/WaveDuration:
            (MissileSpeed>0?MissileSpeed:2000f);
        var wave=War3ImpaleWaveOps.Begin(world,Owner,this,ObjectData,objects,origin,direction,
            WaveDistance,radius,WaveDuration,Damage,AirTime,NormalDuration,HeroDuration,
            StunBuffRawcode,Math.Max(1,Level),_allowedTargets);
        // 611480 invokes 613270 before registering later pulses.
        War3ImpaleWaveOps.Tick(wave,0);
        if(!War3ImpaleWaveOps.Done(wave))return;
        wave.Dispose();
        // Retain the existing presentation carrier; it no longer selects hits.
        War3LineMissileOps.Create(world, Owner, direction, WaveDistance,
            MissileArt, speed, onSweep: null);
    }

    public bool CanAffect(UnitLegacy candidate)=>Owner?.World!=null&&candidate?.Alive==true
        &&!candidate.Removed&&!candidate.Hidden&&!candidate.MagicImmune
        &&candidate.CanBeTargetedBy(Owner,_allowedTargets,ignoreVisibility:true,useHeroSpellRules:true);

}


// 611480 initializes positions/count; 613270 enumerates then advances and
// schedules d01c1. Wave geometry is independent from the visual missile.

// CBuffImpale: 61f460 keeps control pause for duration + air time;
// 61e880 releases air invulnerability before the delayed Force packet.

sealed class RuntimeImpaleBuff : Buff
{
    readonly float damage;
    readonly float airTime;
    readonly float groundDuration;
    public RuntimeImpaleBuff(float damage, float airTime, float groundDuration) {_magic=false; ExpirationRunsWhilePaused=true; this.damage = damage; this.airTime = airTime; this.groundDuration = groundDuration; _airRemaining = Math.Max(0, airTime); _positive = false; _spellStealable=false; }
    float _airRemaining;
    float _oldHeight;
    bool _applied,_airActive;
    public bool Airborne=>_airActive;
    public float ImpactDamage=>damage;
    public override bool AutoDispel=>false;
    public override bool TickRunsWhilePaused=>true;
    public override string Name=>ObjectData?.GetString("Bufftip","Impale")??"Impale";
    protected override void OnBuffAdd()
    {
        var other=Owner.Abilities.OfType<RuntimeImpaleBuff>().FirstOrDefault(b=>b!=this&&b.Airborne);
        _oldHeight=other?._oldHeight??Owner.FlyHeight;
        Owner.FlyHeight=Math.Max(_oldHeight,180f);
        Owner.AddState(StateModType.Stun);Owner.AddState(StateModType.InternalPause);
        Owner.AddState(StateModType.Invulnerable);
        _applied=true;_airActive=true;
    }
    void EndAir()
    {
        if(!_airActive)return;
        _airActive=false;
        Owner.RemoveState(StateModType.Invulnerable);
        Owner.FlyHeight=Owner.Abilities.OfType<RuntimeImpaleBuff>().Any(b=>b!=this&&b.Airborne)
            ?Math.Max(_oldHeight,180f):_oldHeight;
    }
    public override void OnTick(float dt)
    {
        if(_airActive)
        {
            _airRemaining-=Math.Max(0,dt);
            if(_airRemaining<=.000001f)
            {
                EndAir();
                if(Owner.Alive&&!Owner.Removed)
                    Owner.TakeDamage(new DamageData{Source=Caster?.Removed==true?null:Caster,Amount=damage,
                        AttackType=AttackType.Spells,DamageType=DamageType.Force});
            }
        }
        if(Owner.Abilities.Items.Contains(this))base.OnTick(dt);
    }
    protected override void OnBuffRemove()
    {
        if(!_applied)return;
        EndAir();Owner.RemoveState(StateModType.Stun);Owner.RemoveState(StateModType.InternalPause);
        _applied=false;
    }
}
