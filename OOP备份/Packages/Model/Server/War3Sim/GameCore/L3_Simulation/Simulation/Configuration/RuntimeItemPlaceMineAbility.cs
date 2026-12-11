﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityItemPlaceMine（AIpm）：在目标点放置 UnitID 地雷。</summary>


public sealed class RuntimeItemPlaceMineAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public string MineUnitRawcode { get; private set; }="";
    public float PlacementRadius { get; private set; }
    public UnitLegacy LastPlacedMine { get; private set; }

    public void RefreshPlaceMineData()
    {
        int level=Math.Max(1,Level);
        MineUnitRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(MineUnitRawcode.Length>4)MineUnitRawcode=MineUnitRawcode[..4];
        PlacementRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,0));
    }

    public override void OnLevelUp()=>RefreshPlaceMineData();
    public override void OnLevelDown()=>RefreshPlaceMineData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        LastPlacedMine=RuntimeAbilityFactory.SpawnSummoned(
            objects,Owner,MineUnitRawcode,point,0);
    }
}
