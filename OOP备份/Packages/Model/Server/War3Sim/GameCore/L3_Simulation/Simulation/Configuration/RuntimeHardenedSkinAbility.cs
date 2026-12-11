﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Assk / CAbilityStoneSkin: priority 5, before armor and type scaling.</summary>


public sealed class RuntimeHardenedSkinAbility : Ability
{
    public RuntimeHardenedSkinAbility() { _incomingDamagePriority = 5;  }
    public int SkinAttempt { get; set; } = 1;
    public override void OnAdd()=>SkinAttempt=1;
}
