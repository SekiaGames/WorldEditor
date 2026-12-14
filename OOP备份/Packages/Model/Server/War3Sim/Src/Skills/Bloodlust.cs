﻿namespace ET.OpenWC3;



public sealed class Bloodlust : Ability
{
    public override string Name => "嗜血术";
    public Bloodlust() { OrderId = "bloodlust"; Cooldown = 6f; ManaCost = 50f; CastRange = 600f; Learnable = true; MaxLevel = 3; Level = 0; }



}
