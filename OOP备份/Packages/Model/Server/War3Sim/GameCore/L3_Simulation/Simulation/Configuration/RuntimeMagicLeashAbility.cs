﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Magic Leash（Amls/Aerial Shackles）：持续施法期间锁定单位并按秒造成魔法伤害。
/// BuffID 的第一项属于施法者，第二项属于目标。
/// </summary>


public sealed class RuntimeMagicLeashAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    RuntimeMagicLeashBuff _casterBuff;
    RuntimeMagicLeashBuff _targetBuff;
    UnitLegacy _leashedTarget;
    EntityRef<War3ChainLightningBeam> _beam;
    double _remaining;
    double _damageTimer;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override float ExpectedChannelDuration=>_remaining>0
        ?(float)_remaining:NormalDuration;
    public float DamagePerSecond { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string CasterBuffRawcode { get; private set; }="";
    public string TargetBuffRawcode { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshMagicLeashData()
    {
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        var buffs=RuntimeAbilityNumbers.ReadString(
                ObjectData,"BuffID",level).SplitConfig(',',
                StringSplitOptions.RemoveEmptyEntries
                |StringSplitOptions.TrimEntries);
        CasterBuffRawcode=buffs.ElementAtOrDefault(0)??"";
        TargetBuffRawcode=buffs.ElementAtOrDefault(1)
            ??CasterBuffRawcode;
        if(CasterBuffRawcode.Length>4)
            CasterBuffRawcode=CasterBuffRawcode[..4];
        if(TargetBuffRawcode.Length>4)
            TargetBuffRawcode=TargetBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Organic
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshMagicLeashData();
    public override void OnLevelDown()=>RefreshMagicLeashData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.Removed&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)
        &&!target.Abilities.Any(ability=>ability is RuntimeMagicLeashBuff {Immobilizes:true}
            ||ability.Rawcode=="Bmlt")
        &&((_allowedTargets&TargetRules.Relations)!=TargetFlags.Enemy
            ||(Owner?.World?.AreEnemies(Owner,target)??Owner?.Team!=target.Team))
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>CheckTarget(target,point);


    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        RemoveRuntimeBuffs();
        _leashedTarget=target;
        bool heroDuration=target.UsesHeroSpellRules
            ||target.TypeLevel>5&&objects?.Get(target.TypeId)?.GetString("race")=="creeps";
        _remaining=heroDuration?HeroDuration:NormalDuration;
        _damageTimer=.01f;
        _casterBuff=CreateBuff(Owner,CasterBuffRawcode,false);
        _targetBuff=CreateBuff(target,TargetBuffRawcode,true);
        Owner.AddAbility(_casterBuff);
        target.AddAbility(_targetBuff);
        _beam=SpellLightningVisuals.CreateBeam(Owner.World,Owner,target,
            LightningEffects,lifeSpan:float.MaxValue,fadeOut:false);
        Owner.Flags|=UnitFlags.Channeling;
    }

    RuntimeMagicLeashBuff CreateBuff(UnitLegacy target,string rawcode,bool immobilizes)
    {
        var buff=new RuntimeMagicLeashBuff(immobilizes)
        {
            Duration=(float)_remaining+World.TickSeconds,
        };
        BuffTypeData data=objects?.GetBuff(rawcode);
        if(data!=null)buff.BindBuffObjectData(rawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(rawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=(float)_remaining+World.TickSeconds;
        return buff;
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(Owner?.Alive!=true||Owner.Removed||IsDisabled||Owner.Stunned
            ||Owner.Silenced||Owner.State.Sleeping||Owner.Snared
            ||_leashedTarget?.Alive!=true||_leashedTarget.Removed||_targetBuff?.Owner!=_leashedTarget
            ||!_leashedTarget.Abilities.Contains(_targetBuff))
        {
            FinishChannel(interrupted:true);
            return;
        }
        _remaining-=dt;
        _damageTimer-=dt;
        if(_damageTimer<=0)
        {
            _damageTimer+=1f;
            UnitLegacy target=_leashedTarget;
            RuntimeMagicLeashBuff targetBuff=_targetBuff;
            if(DamagePerSecond>0)target.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=DamagePerSecond,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Magic,
            });
            // Damage callbacks can finish this channel or start a new one,
            // including against the same target. Only continue this cast's tick.
            if(!IsChanneling||!ReferenceEquals(_targetBuff,targetBuff)
                ||!ReferenceEquals(_leashedTarget,target))return;
            if(!target.Alive)
            {
                FinishChannel(interrupted:true);
                return;
            }
        }
        if(_remaining<=0)FinishChannel(interrupted:false);
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        _remaining=0;
        _damageTimer=0;
        RemoveRuntimeBuffs();
        _leashedTarget=null;
    }

    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        RemoveRuntimeBuffs();
        base.OnRemove();
    }

    void RemoveRuntimeBuffs()
    {
        if(_beam.Entity is { } beam)War3ChainLightningBeamSystem.Cancel(beam);_beam=default;
        if(_casterBuff?.Owner!=null
            &&_casterBuff.Owner.Abilities.Contains(_casterBuff))
            _casterBuff.Owner.RemoveAbility(_casterBuff);
        if(_targetBuff?.Owner!=null
            &&_targetBuff.Owner.Abilities.Contains(_targetBuff))
            _targetBuff.Owner.RemoveAbility(_targetBuff);
        _casterBuff=null;
        _targetBuff=null;
    }
}



public sealed class RuntimeMagicLeashBuff(bool immobilizes) : Buff
{
    public override bool Positive=>!immobilizes;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Magic Leash")??"Magic Leash";
    public bool Immobilizes=>immobilizes;
    protected override void OnBuffAdd()
    {
        if(immobilizes)Owner.AddState(StateModType.Stun);
    }
    protected override void OnBuffRemove()
    {
        if(immobilizes)Owner.RemoveState(StateModType.Stun);
    }
}
