﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeInvisibilityAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float TransitionTime { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshInvisibilityData()
    {
        int level=Math.Max(1,Level);
        TransitionTime=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Organic
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshInvisibilityData();
    public override void OnLevelDown()=>RefreshInvisibilityData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>CheckTarget(target,point);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        float duration=target.IsHero?HeroDuration:NormalDuration;
        RuntimeInvisibilityBuff existing=target.GetAbility<RuntimeInvisibilityBuff>();
        if(existing!=null)
        {
            existing.Caster=Owner;existing.SourceAbility=this;
            existing.RefreshDuration(duration);
            return;
        }
        var buff=new RuntimeInvisibilityBuff(TransitionTime)
            {Caster=Owner,SourceAbility=this};
        string rawcode=BuffRawcodes.FirstOrDefault()??"";
        BuffTypeData data=objects?.GetBuff(rawcode);
        if(data!=null)buff.BindBuffObjectData(rawcode,data,Math.Max(1,Level),
            Owner,this);
        else buff.BindObjectData(rawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=duration;
        buff.Permanent=duration<=0;
        target.AddAbility(buff);
    }
}



public sealed class RuntimeInvisibilityBuff(float transitionTime) : Buff
{
    float _transitionRemaining;
    internal float TransitionRemaining { get => _transitionRemaining; set => _transitionRemaining = value; }
    bool _invisible;
    internal bool Invisible => _invisible;
    bool _autoAttackSuppressed;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Invisibility")??"Invisibility";
    public float TransitionTime=>transitionTime;

    public void RefreshDuration(float duration)
    {
        // 611920 uses timed-buff refresh 514320 for an existing Binv. It
        // extends expiry without removing the unit's invisibility contribution.
        Duration=duration<=0?0:Math.Max(duration,Permanent?0:RemainingSeconds);
        Permanent=duration<=0;
        RefreshExpiration();
    }

    protected override void OnBuffAdd()
    {
        _transitionRemaining=Math.Max(0,transitionTime);
        // 6f61f710 在交给单位淡入服务 64bfb0 之前先广播 0xd01de；CBuffInvisibility
        // 的 6f6256a0 -> 6f60b2e0 要求自身 +20 的 100 位已置，随后给
        // CAbilityAttack+220 加一、并用 47fb50 取消当前一次攻击。该计数从淡入
        // 开始就生效（不是等淡入结束），因此在这里授予。
        SuppressAutoAttack();
        if(_transitionRemaining<=0)ApplyInvisibility();
    }

    protected override void OnBuffRemove()
    {
        // 6f613da0 先撤销隐身来源与 6773f0 淡入，再对仍持有的 220 计数调用
        // 478020 撤销一份；攻击破隐（6f626880 移除 Buff）也走这里。
        ReleaseAutoAttackSuppression();
        if(!_invisible)return;
        Owner.RemoveState(StateModType.Invisible);
        _invisible=false;
    }


    public override void OnOwnerActionStarted()
    {
        if(Owner?.Abilities.Contains(this)==true)Owner.RemoveAbility(this);
    }

    internal void ApplyInvisibility()
    {
        if(_invisible)return;
        Owner.AddState(StateModType.Invisible);
        _invisible=true;
    }

    void SuppressAutoAttack()
    {
        if(_autoAttackSuppressed||Owner?.Attack==null)return;
        Owner.AddState(StateModType.DisableAutoAttack);
        _autoAttackSuppressed=true;
    }

    void ReleaseAutoAttackSuppression()
    {
        if(!_autoAttackSuppressed)return;
        _autoAttackSuppressed=false;
        Owner?.RemoveState(StateModType.DisableAutoAttack);
    }
}
