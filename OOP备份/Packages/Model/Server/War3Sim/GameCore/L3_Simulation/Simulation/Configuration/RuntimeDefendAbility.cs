using System;
namespace ET.OpenWC3.Game;

/// <summary>Footman Defend (Adef): attack-type mitigation and movement penalty.</summary>


public sealed class RuntimeDefendAbility : Ability
{
    public RuntimeDefendAbility() { _incomingDamagePriority = 6; }
    internal string ActivateOrder{get;set;}="defend";
    internal string DeactivateOrder{get;set;}="undefend";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active=>DefendSystem.Active(this);
    public float RangedDamageFactor { get; internal set; }
    public float MoveSpeedReduction { get; internal set; }
    public float DeflectChance { get; internal set; }
    public float MagicDamageFactor { get; internal set; }
    public float DeflectedPierceFactor { get; internal set; }
    public float DeflectedMagicFactor { get; internal set; }

    public void RefreshDefendData()=>DefendSystem.RefreshData(this);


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
