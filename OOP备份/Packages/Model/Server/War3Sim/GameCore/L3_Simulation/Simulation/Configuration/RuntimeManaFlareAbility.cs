using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ET.OpenWC3.Game;

/// <summary>Amfl: observe committed spell payments while channeling.</summary>


public sealed class RuntimeManaFlareAbility(War3ObjectData objects) : Ability
{
    internal void ApplyOnRemove()
    {
        if(IsCasting)FinishChannel(true);
                else AbilityDispatchSystem.OnCastFinished(this, true,false);
                if(Owner?.World?.Scene is { } scene)
                    ET.EventSystem.Instance.Publish(scene,new War3ManaFlareReactionRegistered{Ability=this,Registered=false});
    }

    internal War3ObjectData Objects=>objects;
    internal RuntimeManaFlareBuff _buff;
    UnitManaFlare State()=>Owner?.EcsUnit?.GetComponent<UnitManaFlare>();
    internal UnitManaFlare Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitManaFlare>()??u.AddComponent<UnitManaFlare>();}return s;}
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
    public bool AcceptsCastOrder(int orderId)=>orderId is 0 or 852512?!Active
        :orderId==852513&&CanDeactivate;

    public bool AllowsQueue(UnitLegacy target,Vec2 point)
    {
        if(!Active)return true;
        TryDeactivate();return false;
    }

    internal void RegisterReactions()
    {
        if(Owner?.World?.Scene is { } scene)
            ET.EventSystem.Instance.Publish(scene,new War3ManaFlareReactionRegistered{Ability=this,Registered=true});
    }


    public void NotifyBuffEnded(RuntimeManaFlareBuff buff)
    {
        if(!ReferenceEquals(_buff,buff))return;
        _buff=null;
        if(IsCasting)FinishChannel(false);
    }


    public bool CanObserve(UnitLegacy unit)=>Active&&unit?.Alive==true&&!unit.Removed
        &&Vec2.Dist(unit.Pos,Owner.Pos)<=ConfiguredAreaOfEffect&&CanReactTo(unit);
    public bool CanReactTo(UnitLegacy unit)=>unit.CanBeTargetedBy(Owner,ConfiguredTargets|TargetFlags.Alive,useHeroSpellRules:true)
        &&(unit.IsHero||HasSpell(unit));
    // Native 4703a0(1) checks CAbilitySpell classification, not maximum mana.
    // Stock economic/physical buttons do not belong to that class.
    static bool HasSpell(UnitLegacy unit)=>unit.Abilities.Any(ability=>!ability.IsPassive
        &&!string.IsNullOrEmpty(ability.Rawcode)&&ability.TargetMode!=AbilityTargetMode.Any
        &&ability is not Buff && !ability.HasOrderBehavior
            &&!(ability is ObjectDataAbility harvestAbility && HarvestAbilitySystem.Matches(harvestAbility))
            &&!(ability is ObjectDataAbility returnAbility && ReturnResourceAbilitySystem.Matches(returnAbility))
            &&ability is not RuntimeProductionQueueAbility and not RuntimeCargoHoldAbility
            &&!(ability is ObjectDataAbility shadowMeldAbility && ShadowMeldSystem.Matches(shadowMeldAbility))
            &&!(ability is ObjectDataAbility tauntAbility && TauntAbilitySystem.Matches(tauntAbility))
            &&!(ability is ObjectDataAbility eatTree && EatTreeAbilitySystem.Matches(eatTree))
            &&!(ability is ObjectDataAbility sentinel && SentinelAbilitySystem.Matches(sentinel))
            &&!(ability is ObjectDataAbility repair && RepairAbilitySystem.Matches(repair)));
}

public sealed class RuntimeManaFlareBuff : Buff

{
    readonly float _armor;
    public RuntimeManaFlareBuff(float armor) { _armor=armor; _magic=false; }

    internal float InitialArmor=>_armor;
    protected override void OnBuffAdd()=>ManaFlareBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>ManaFlareBuffSystem.OnBuffRemove(this);
}
