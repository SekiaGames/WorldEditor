﻿using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed class DevotionAura : AuraAbility
{
    public override string Name => "虔诚光环";
    public DevotionAura() { OrderId = "devotion"; Learnable = true; MaxLevel = 3; Level = 0; AffectsAllies = true; Radius = 900f; }
    public float ArmorBonus => GetLevelFloat("Data", 1, 0f);
    public override void OnTick(float dt)
    {
        Radius = GetLevelFloat("Area", 0, 0f);
        base.OnTick(dt);
    }
}
