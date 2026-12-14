using System;

namespace ET.OpenWC3.Game;

// CAbilityBlightedGoldMine +2fc -> 4c5320 -> 5926e0 starts Unsummon.
// Ordinary/entangled mines instead set life to zero (5c8ebb/4c5355).


public sealed class RuntimeGoldMineDepletion : Ability
{
    internal void ApplyOnRemove()
    {
        Owner.State.Remove(StateModType.RepairDisabled);
                foreach(Ability ability in Owner.Abilities.Snapshot())
                    if(ability!=this)ability.Enable(AbilityDisableType.Construction);
    }

    internal void ApplyOnAdd()
    {
        Owner.CancelOrders();
                Owner.AnimationBehaviorVersion++;
                Owner.AnimationQueue.Clear();
                Owner.State.Add(StateModType.RepairDisabled);
                foreach(Ability ability in Owner.Abilities.Snapshot())
                    if(ability!=this)ability.Disable(AbilityDisableType.Construction);
    }

    readonly float _lifePerSecond;
    readonly float _refundRatio;
    readonly int _goldCost,_lumberCost;
    readonly Action<int,int> _refund;
    internal float LifePerSecond => _lifePerSecond;
    internal float RefundRatio => _refundRatio;
    internal int GoldCost => _goldCost;
    internal int LumberCost => _lumberCost;
    internal Action<int,int> Refund => _refund;

    public RuntimeGoldMineDepletion(War3ObjectData objects,UnitLegacy mine,Action<int,int> refund)
    {
        var unsummon=objects?.GetAbility("Auns");
        _lifePerSecond=Math.Max(0f,unsummon?.GetFloat("DataB",1,0,50f)??50f);
        _refundRatio=Math.Max(0f,unsummon?.GetFloat("DataA",1,0,.5f)??.5f);
        var data=objects?.Get(mine.TypeId);
        _goldCost=Math.Max(0,data?.GetInt("goldcost",0)??0);
        _lumberCost=Math.Max(0,data?.GetInt("lumbercost",0)??0);
        _refund=refund;
    }

    public override string Name=>"Depleted Mine Unsummon";
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;



}
