﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Assk / CAbilityStoneSkin: priority 5, before armor and type scaling.</summary>


public sealed class RuntimeHardenedSkinAbility : Ability
{
    internal void ApplyOnAdd()
    {
        SkinAttempt=1;
    }

    public RuntimeHardenedSkinAbility() { _incomingDamagePriority = 5;  }
    public int SkinAttempt { get; set; } = 1;

}
