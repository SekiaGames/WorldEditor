using System;
namespace ET.OpenWC3;



public sealed class Blink : Ability
{
    public override string Name => "闪烁";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public float MinimumRange => Math.Max(0,GetLevelFloat("DataB",fallback:0f));
    public float MaximumRange => Math.Max(0,GetLevelFloat("DataA",fallback:0f));
    public Blink() { OrderId = "blink"; Cooldown = 10f; ManaCost = 50f; Learnable = true; MaxLevel = 3; Level = 0; }

    bool DestinationPathable(Vec2 point)=>Owner?.World?.Terrain!=null
        &&Owner.World.Terrain.IsPathable(point.X,point.Y,Owner.MovementType,Owner.CollisionSize);

    // Native landing callback 49eeb0 -> 1bfce0 uses fog-state mask 6:
    // visible and explored fog are allowed; unexplored black mask is not.
    internal bool DestinationAllowed(Vec2 point)=>DestinationPathable(point)
        &&!(Owner.World.FogOfWar?.IsMaskedToPlayer(Owner.PlayerId,point.X,point.Y)??false);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&Owner!=null&&DestinationPathable(point)
        &&Vec2.Dist(Owner.Pos,point)>=MinimumRange;

    public override void OnEffect(UnitLegacy target, Vec2 point)=>BlinkAbilitySystem.OnEffect(this,target,point);

}
