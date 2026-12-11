using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ET.OpenWC3.Game;

/// <summary>Amfl: observe committed spell payments while channeling.</summary>


public sealed class RuntimeManaFlareAbility(War3ObjectData objects) : Ability
{
    RuntimeManaFlareBuff _buff;
    UnitManaFlare State()=>Owner?.EcsUnit?.GetComponent<UnitManaFlare>();
    UnitManaFlare Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitManaFlare>()??u.AddComponent<UnitManaFlare>();}return s;}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active=>_buff!=null&&Owner?.Alive==true&&!Owner.Removed;
    public float Remaining=>_buff?.RemainingSeconds??0;
    public float ReactionReadyAt{get=>(float)(State()?.ReactionReadyAt??0);set{var s=Ensure();if(s!=null)s.ReactionReadyAt=value;}}
    public System.Collections.Generic.IReadOnlyList<string> ReactionLightningEffects
        =>LightningEffects.Count>0?LightningEffects:_buff?.LightningEffects??System.Array.Empty<string>();
    public bool CanDeactivate=>Active&&Owner.World.GameplayConfig.CanDeactivateManaFlare
        &&!IsDisabled;
    public bool TryDeactivate()
    {
        if(!CanDeactivate)return false;
        FinishChannel(true);return true;
    }
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:Active?852513:852512;
    public override bool CheckCastOrder(int orderId)=>orderId is 0 or 852512?!Active
        :orderId==852513&&CanDeactivate;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>Active
        ?target==null&&CanDeactivate:base.CheckCanUse(target,point);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)
    {
        if(!Active)return true;
        TryDeactivate();return false;
    }
    public override float ExpectedChannelDuration=>Math.Max(0,GetLevelFloat("Dur"));
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&Owner?.Alive==true&&!Owner.Removed&&!Active&&!Owner.State.Channeling;
    void RegisterReactions()
    {
        if(Owner?.World?.Scene is { } scene)
            ET.EventSystem.Instance.Publish(scene,new War3ManaFlareReactionRegistered{Ability=this,Registered=true});
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        RegisterReactions();
        string id=BuffRawcodes.FirstOrDefault()??"Bmfl";
        var buff=new RuntimeManaFlareBuff(Math.Max(0,GetLevelFloat("DataE")))
            {Caster=Owner,SourceAbility=this};
        var data=objects?.GetBuff(id);
        if(data!=null)buff.BindBuffObjectData(id,data,Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(id,ObjectData,Math.Max(1,Level));
        buff.Duration=ExpectedChannelDuration;
        buff.Permanent=buff.Duration<=0;
        _buff=buff;var s=Ensure();if(s!=null)s.ReactionReadyAt=Owner.World.Now;
        Owner.AddAbility(buff);
        Owner.Flags|=UnitFlags.Channeling;
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(Active&&(Owner.State.Stunned||Owner.State.Sleeping||Owner.Silenced||IsDisabled))
            FinishChannel(true);
    }
    public void NotifyBuffEnded(RuntimeManaFlareBuff buff)
    {
        if(!ReferenceEquals(_buff,buff))return;
        _buff=null;
        if(IsCasting)FinishChannel(false);
    }
    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        var buff=_buff;_buff=null;
        if(buff!=null)Owner.RemoveAbility(buff);
    }
    public override void OnRemove()
    {
        if(IsCasting)FinishChannel(true);
        else OnCastFinished(true,false);
        if(Owner?.World?.Scene is { } scene)
            ET.EventSystem.Instance.Publish(scene,new War3ManaFlareReactionRegistered{Ability=this,Registered=false});
    }
    public override void OnDeath()
    { base.OnDeath();OnCastFinished(true,false); }

    public bool CanObserve(UnitLegacy unit)=>Active&&unit?.Alive==true&&!unit.Removed
        &&Vec2.Dist(unit.Pos,Owner.Pos)<=ConfiguredAreaOfEffect&&CanReactTo(unit);
    public bool CanReactTo(UnitLegacy unit)=>unit.CanBeTargetedBy(Owner,ConfiguredTargets|TargetFlags.Alive,useHeroSpellRules:true)
        &&(unit.IsHero||HasSpell(unit));
    // Native 4703a0(1) checks CAbilitySpell classification, not maximum mana.
    // Stock economic/physical buttons do not belong to that class.
    static bool HasSpell(UnitLegacy unit)=>unit.Abilities.Any(ability=>!ability.IsPassive
        &&!string.IsNullOrEmpty(ability.Rawcode)&&ability.TargetMode!=AbilityTargetMode.Any
        &&ability is not Buff && !ability.HasOrderBehavior && ability is not RuntimeRepairAbility
            and not RuntimeHarvestAbility and not RuntimeReturnResourceAbility
            and not RuntimeProductionQueueAbility and not RuntimeCargoHoldAbility
            and not RuntimeShadowMeldAbility and not RuntimeSentinelAbility
            and not RuntimeTauntAbility and not RuntimeEatTreeAbility);
}

public sealed class RuntimeManaFlareBuff : Buff

{
    readonly float _armor;
    public RuntimeManaFlareBuff(float armor) { _armor=armor; _magic=false; }

    public override string Name=>"Mana Flare";
    public override bool AutoDispel=>false;
    bool _applied;
    protected override void OnBuffAdd(){Owner.ArmorBonus+=_armor;_applied=true;}
    protected override void OnBuffRemove()
    {
        if(_applied){Owner.ArmorBonus-=_armor;_applied=false;}
        if(Owner?.World?.SceneRef.Entity is { } s)
            ET.EventSystem.Instance.Publish(s,new War3ManaFlareBuffEnded{Buff=this});
    }
}
