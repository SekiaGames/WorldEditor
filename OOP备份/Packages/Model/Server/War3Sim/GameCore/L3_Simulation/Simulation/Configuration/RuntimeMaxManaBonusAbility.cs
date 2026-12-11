﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityMaxManaBonus（AImm）：DataA 提供可叠加的最大魔法增量。</summary>


public sealed class RuntimeMaxManaBonusAbility : Ability
{
    float _applied;
    public float MaximumManaBonus { get; private set; }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    public void RefreshMaximumManaBonus()
    {
        MaximumManaBonus=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",Math.Max(1,Level),0);
        Apply(MaximumManaBonus);
    }

    public override void OnAdd()=>Apply(MaximumManaBonus);
    public override void OnSpawn()=>Apply(MaximumManaBonus);
    public override void OnLevelUp()=>RefreshMaximumManaBonus();
    public override void OnLevelDown()=>RefreshMaximumManaBonus();
    public override void OnRemove()=>Apply(0);

    void Apply(float value)
    {
        if(Owner==null||Math.Abs(value-_applied)<.0001f)return;
        float delta=value-_applied;
        Owner.MaxManaBonus+=delta;
        if(delta>0)Owner.Mana+=delta;
        else Owner.Mana=MathF.Min(Owner.Mana,Owner.MaxMana);
        _applied=value;
    }
}
