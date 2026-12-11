﻿namespace ET.OpenWC3;



public sealed partial class UnitLegacy
{
    internal bool infoPanelNameSpawnInitialized;
    // Native CUnit+5c bit 40000 persists across ordinary owner changes.
    public bool InfoPanelNameFlag {get;internal set;}
}
