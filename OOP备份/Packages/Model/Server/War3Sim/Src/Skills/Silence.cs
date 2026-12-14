﻿namespace ET.OpenWC3;



public sealed class Silence : Ability
{
    public override string Name => "沉默";
    public float AreaOfEffect = 200f;
    public float SilenceDuration = 8f;
    public Silence() { OrderId = "silence"; Cooldown = 15f; ManaCost = 90f; Learnable = true; MaxLevel = 3; Level = 0; }



}
