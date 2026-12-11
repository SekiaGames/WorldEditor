﻿namespace ET.OpenWC3;



public sealed partial class UnitLegacy
{
    // Native CUnit+5c bit 40000 persists across ordinary owner changes.
    public bool InfoPanelNameFlag {get;internal set;}

    UnitInfoPanelState InfoPanelState =>
        EcsUnit.GetComponent<UnitInfoPanelState>() ?? EcsUnit.AddComponent<UnitInfoPanelState>();

    internal bool InfoPanelNameSpawnInitialized
    {
        get => InfoPanelState.SpawnInitialized;
        set => InfoPanelState.SpawnInitialized = value;
    }
}
