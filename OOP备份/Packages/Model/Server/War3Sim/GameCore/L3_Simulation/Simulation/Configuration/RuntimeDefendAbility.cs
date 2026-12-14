using System;
namespace ET.OpenWC3.Game;

/// <summary>Footman Defend (Adef): attack-type mitigation and movement penalty.</summary>


public sealed class RuntimeDefendAbility : Ability
{
    public RuntimeDefendAbility() { _incomingDamagePriority = 6; }
    internal string ActivateOrder=>OrderOrDefault("Order","defend");
    internal string DeactivateOrder=>OrderOrDefault("Unorder","undefend");
    string OrderOrDefault(string field,string fallback)
    {
        string value=GetLevelString(field,0);
        return string.IsNullOrWhiteSpace(value)?fallback:value;
    }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active=>DefendSystem.Active(this);
    public float RangedDamageFactor=>Math.Max(0,GetLevelFloat("DataA",0,1));
    public float MoveSpeedReduction=>Math.Clamp(GetLevelFloat("DataC",0,0),0,1);
    public float DeflectChance=>Math.Clamp(GetLevelFloat("DataF",0,0)/100f,0,1);
    public float MagicDamageFactor=>Math.Max(0,GetLevelFloat("DataE",0,1));
    public float DeflectedPierceFactor=>Math.Max(0,GetLevelFloat("DataG",0,0));
    public float DeflectedMagicFactor=>Math.Max(0,GetLevelFloat("DataH",0,1));

    public override void OnAdd()=>SyncOrder();
    internal void SyncOrder()=>OrderId=Active?DeactivateOrder:ActivateOrder;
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
