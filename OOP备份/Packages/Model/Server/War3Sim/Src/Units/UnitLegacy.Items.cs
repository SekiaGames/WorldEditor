﻿namespace ET.OpenWC3;

// UnitLegacy only sequences component deltas; each component owns its calculations.


public sealed partial class UnitLegacy
{
    /// <summary>当前已装备物品加成总和，供展示与幻象复制使用。</summary>
    public ItemBonus ItemBonuses => Stats.ItemBonuses;


}
