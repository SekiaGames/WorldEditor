﻿using System;

namespace ET.OpenWC3.Game;

// CAbilityBlightedGoldMine +2fc -> 4c5320 -> 5926e0 starts Unsummon.
// Ordinary/entangled mines instead set life to zero (5c8ebb/4c5355).


public sealed class RuntimeGoldMineDepletion : Ability
{
    readonly float _lifePerSecond;
    readonly float _refundRatio;
    readonly int _goldCost,_lumberCost;
    readonly Action<int,int> _refund;
    float _removedLife;
    int _goldRefunded,_lumberRefunded;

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

    public override void OnAdd()
    {
        Owner.CancelOrders();
        Owner.AnimationBehaviorVersion++;
        Owner.AnimationQueue.Clear();
        Owner.State.Add(StateModType.RepairDisabled);
        foreach(Ability ability in Owner.Abilities.Snapshot())
            if(ability!=this)ability.Disable(AbilityDisableType.Construction);
    }

    public override void OnRemove()
    {
        Owner.State.Remove(StateModType.RepairDisabled);
        foreach(Ability ability in Owner.Abilities.Snapshot())
            if(ability!=this)ability.Enable(AbilityDisableType.Construction);
    }

    public override void OnTick(float dt)
    {
        if(Owner?.Alive!=true||Owner.Removed)return;
        float amount=Math.Min(Owner.Health.Life,_lifePerSecond*dt);
        _removedLife+=amount;
        Owner.Health.Life-=amount;
        float fraction=Math.Clamp(_removedLife/Owner.MaxLife,0f,1f)*_refundRatio;
        int gold=(int)MathF.Floor(_goldCost*fraction);
        int lumber=(int)MathF.Floor(_lumberCost*fraction);
        _refund?.Invoke(gold-_goldRefunded,lumber-_lumberRefunded);
        _goldRefunded=gold;_lumberRefunded=lumber;
        if(Owner.Health.Life<=0f)Owner.Death.Die(null,allowBounty:false);
    }
}
