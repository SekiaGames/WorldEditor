﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Footman Defend (Adef): attack-type mitigation and movement penalty.</summary>


public sealed class RuntimeDefendAbility : Ability
{
    public RuntimeDefendAbility() { _incomingDamagePriority = 6; }
    float _appliedSpeed;
    string _activateOrder="defend",_deactivateOrder="undefend";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active { get; private set; }
    internal int? LastDirectionalOrderTick { get; set; }
    internal bool? LastDirectionalOrderActive { get; set; }
    public float RangedDamageFactor { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float DeflectChance { get; private set; }
    public float MagicDamageFactor { get; private set; }
    public float DeflectedPierceFactor { get; private set; }
    public float DeflectedMagicFactor { get; private set; }

    public void RefreshDefendData()
    {
        int level=Math.Max(1,Level);
        RangedDamageFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,1));
        MoveSpeedReduction=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0),0,1);
        DeflectChance=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataF",level,0)/100f,0,1);
        MagicDamageFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,1));
        DeflectedPierceFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataG",level,0));
        DeflectedMagicFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataH",level,1));
        _activateOrder=RuntimeAbilityNumbers.ReadString(ObjectData,"Order",level);
        _deactivateOrder=RuntimeAbilityNumbers.ReadString(ObjectData,"Unorder",level);
        if(string.IsNullOrWhiteSpace(_activateOrder))_activateOrder="defend";
        if(string.IsNullOrWhiteSpace(_deactivateOrder))_deactivateOrder="undefend";
        OrderId=Active?_deactivateOrder:_activateOrder;
    }

    public override void OnLevelUp()=>RefreshDefendData();
    public override void OnLevelDown()=>RefreshDefendData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:Active?852056:852055;
    public override bool CheckCastOrder(int orderId)=>orderId==852055&&!Active
        ||orderId==852056&&Active;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>SetActive(CastOrderId==852055);
    public override void OnRemove()=>SetActive(false);
    public override void OnDeath()=>SetActive(false);

    public void SetActive(bool active)
    {
        if(Active==active)return;
        Active=active;
        if(Owner!=null)
        {
            if(active)
            {
                _appliedSpeed=Owner.MoveSpeedBase*MoveSpeedReduction;
                Owner.SpeedBonus-=_appliedSpeed;
                Owner.AnimationProperties.Add("defend");
            }
            else
            {
                Owner.SpeedBonus+=_appliedSpeed;
                _appliedSpeed=0;
                Owner.AnimationProperties.Remove("defend");
            }
            Owner.AnimationRequestVersion++;
        }
        OrderId=Active?_deactivateOrder:_activateOrder;
    }

}
