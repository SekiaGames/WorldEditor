using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityItemPlaceMine（AIpm）：在目标点放置 UnitID 地雷。</summary>


public sealed class RuntimeItemPlaceMineAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public string MineUnitRawcode { get { string value=GetLevelString("UnitID",0);
        return value.Length>4?value[..4]:value; } }
    public float PlacementRadius=>Math.Max(0,GetLevelFloat("Area",0,0));
    public UnitLegacy LastPlacedMine { get; internal set; }
    internal War3ObjectData Objects=>objects;

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>ItemPlaceMineAbilitySystem.OnEffect(this,target,point);

}
