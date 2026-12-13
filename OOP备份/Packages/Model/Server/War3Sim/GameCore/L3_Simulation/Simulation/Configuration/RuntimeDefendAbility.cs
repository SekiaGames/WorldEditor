using System;
namespace ET.OpenWC3.Game;

/// <summary>Footman Defend (Adef): attack-type mitigation and movement penalty.</summary>


public sealed class RuntimeDefendAbility : Ability
{
    public RuntimeDefendAbility() { _incomingDamagePriority = 6; }
    string ActivateOrder{get;set;}="defend";
    string DeactivateOrder{get;set;}="undefend";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active=>DefendSystem.Active(this);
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
        ActivateOrder=RuntimeAbilityNumbers.ReadString(ObjectData,"Order",level);
        DeactivateOrder=RuntimeAbilityNumbers.ReadString(ObjectData,"Unorder",level);
        if(string.IsNullOrWhiteSpace(ActivateOrder))ActivateOrder="defend";
        if(string.IsNullOrWhiteSpace(DeactivateOrder))DeactivateOrder="undefend";
        OrderId=Active?DeactivateOrder:ActivateOrder;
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
        DefendSystem.Apply(this,active);
        OrderId=Active?DeactivateOrder:ActivateOrder;
    }

}
