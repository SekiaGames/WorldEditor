﻿namespace ET.OpenWC3;



public sealed class Bloodlust : Ability
{
    public override string Name => "嗜血术";
    public Bloodlust() { OrderId = "bloodlust"; Cooldown = 6f; ManaCost = 50f; CastRange = 600f; Learnable = true; MaxLevel = 3; Level = 0; }
    public override bool CheckCanTarget(UnitLegacy target, Vec2 point)
        => target == null || (target.Alive && target.Team == Owner.Team);
    public override void OnEffect(UnitLegacy target, Vec2 point)=>BloodlustAbilitySystem.OnEffect(this,target,point);

}
