﻿using System;
namespace ET.OpenWC3;

// Native mine ability family. Resource/worker execution still uses the existing host services.


public abstract class CAbilityGoldMineBase : Ability
{
    public CAbilityGoldMineBase() { _isPassiveOverride = true; }
    public override string Name=>ObjectData?.GetString("Name","Gold Mine")??"Gold Mine";
}


public sealed class CAbilityGoldMine : CAbilityGoldMineBase
{
    // 4d0770 writes the weak unit identity +cc/+d0; host UnitLegacy reference is the current resolver projection.
    WeakReference<UnitLegacy> _overlayCc;
    public UnitLegacy OverlayCc
    { get=>_overlayCc!=null&&_overlayCc.TryGetTarget(out var unit)?unit:null;
      internal set=>_overlayCc=value==null?null:new(value); }
}


public class CAbilityPossessedGoldMine : CAbilityGoldMineBase
{
    // 4c7090 writes the underlying mine's identity +84/+88.
    WeakReference<UnitLegacy> _underlying84;
    public UnitLegacy Underlying84
    { get=>_underlying84!=null&&_underlying84.TryGetTarget(out var unit)?unit:null;
      internal set=>_underlying84=value==null?null:new(value); }
}
