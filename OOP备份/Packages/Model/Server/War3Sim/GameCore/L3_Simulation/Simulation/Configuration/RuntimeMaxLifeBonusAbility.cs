﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityMaxLifeBonus（AIml）：DataA 提供可叠加的最大生命增量。</summary>


public sealed class RuntimeMaxLifeBonusAbility : Ability
{
    float _applied;
    public float MaximumLifeBonus { get; private set; }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    public void RefreshMaximumLifeBonus()
    {
        MaximumLifeBonus=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",Math.Max(1,Level),0);
        Apply(MaximumLifeBonus);
    }

    public override void OnAdd()=>Apply(MaximumLifeBonus);
    public override void OnSpawn()=>Apply(MaximumLifeBonus);
    public override void OnLevelUp()=>RefreshMaximumLifeBonus();
    public override void OnLevelDown()=>RefreshMaximumLifeBonus();
    public override void OnRemove()=>Apply(0);

    void Apply(float value)
    {
        if(Owner==null||Math.Abs(value-_applied)<.0001f)return;
        float delta=value-_applied;
        Owner.MaxLifeBonus+=delta;
        if(delta>0)Owner.Life+=delta;
        else Owner.Life=MathF.Min(Owner.Life,Owner.MaxLife);
        _applied=value;
    }
}
