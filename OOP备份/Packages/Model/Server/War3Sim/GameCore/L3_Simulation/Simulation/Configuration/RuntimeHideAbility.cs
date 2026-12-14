using System;
﻿namespace ET.OpenWC3.Game;

/// <summary>Ahid / CAbilityHide: the physical ambush command, separate from Ashm.</summary>


public sealed class RuntimeHideAbility : Ability
{
    internal void ApplyOnRemove()
    {
        SetActiveInternal(false);
    }

    internal void ApplyOnAdd()
    {
        OrderId="ambush";
    }

    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    UnitHideState State()=>Owner?.EcsUnit?.GetComponent<UnitHideState>();
    UnitHideState Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitHideState>()??u.AddComponent<UnitHideState>();}return s;}
    public bool Active{get=>State()?.Active??false;private set{var s=Ensure();if(s!=null)s.Active=value;}}
    bool Suppressed{get=>State()?.Suppressed??false;set{var s=Ensure();if(s!=null)s.Suppressed=value;}}
    public RuntimeHideAbility(){OrderId="ambush";_isPassiveOverride = false;}

    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:852131;
    public override bool CheckCastOrder(int orderId)=>orderId is 0 or 852131;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>target==null&&Level>0
        &&Owner?.Alive==true&&!Owner.Removed&&!Owner.Stunned&&!IsDisabled&&!IsRuntimeLocked;
    internal void SetActiveInternal(bool active)
    {
        if(Active==active)return;
        Active=active;
        // 4ed410/4f0210 own one attack +220 reference. Ahid itself does
        // not call a fade service or add Invisible; Apiv remains independent.
        if(active&&Owner.Attack!=null){Owner.AddState(StateModType.DisableAutoAttack);Suppressed=true;}
        else if(!active&&Suppressed){Owner.RemoveState(StateModType.DisableAutoAttack);Suppressed=false;}
    }

    public override void OnDeath(){SetActiveInternal(false);base.OnDeath();}



}
