﻿using System;
namespace ET.OpenWC3;

// Native mine ability family. Resource/worker execution still uses the existing host services.


public abstract class CAbilityGoldMineBase : Ability
{
    public CAbilityGoldMineBase() { _isPassiveOverride = true; }
}


public sealed class CAbilityGoldMine : CAbilityGoldMineBase
{
    // 4d0770 writes the weak unit identity +cc/+d0; host UnitLegacy reference is the current resolver projection.
    public UnitLegacy OverlayCc
    { get=>GoldMineState.OverlayCc is {} weak&&weak.TryGetTarget(out var unit)?unit:null;
      internal set=>GoldMineState.OverlayCc=value==null?null:new WeakReference<UnitLegacy>(value); }
}


public class CAbilityPossessedGoldMine : CAbilityGoldMineBase
{
    // 4c7090 writes the underlying mine's identity +84/+88.
    public UnitLegacy Underlying84
    { get=>GoldMineState.Underlying84 is {} weak&&weak.TryGetTarget(out var unit)?unit:null;
      internal set=>GoldMineState.Underlying84=value==null?null:new WeakReference<UnitLegacy>(value); }
}
