﻿namespace ET.OpenWC3;



public sealed class Silence : Ability
{
    public override string Name => "沉默";
    public float AreaOfEffect = 200f;
    public float SilenceDuration = 8f;
    public Silence() { OrderId = "silence"; Cooldown = 15f; ManaCost = 90f; Learnable = true; MaxLevel = 3; Level = 0; }
    public override void OnLevelUp() { SilenceDuration = 6f + 3f * Level; AreaOfEffect = 180f + 20f * Level; }

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        var w = Owner.World;
        {}
        var targets = w.RentEnemiesInRange(Owner, point, AreaOfEffect);
        try
        {
            for (int i = 0; i < targets.Count; i++)
                targets[i].AddAbility(new SilenceBuff(SilenceDuration));
        }
        finally { w.ReturnEnemiesInRange(targets); }
    }
}
