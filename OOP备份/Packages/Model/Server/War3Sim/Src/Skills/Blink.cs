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
    bool DestinationAllowed(Vec2 point)=>DestinationPathable(point)
        &&!(Owner.World.FogOfWar?.IsMaskedToPlayer(Owner.PlayerId,point.X,point.Y)??false);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&Owner!=null&&DestinationPathable(point)
        &&Vec2.Dist(Owner.Pos,point)>=MinimumRange;

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        var caster = Owner;
        float dist = Vec2.Dist(caster.Pos, point);
        Vec2 dest = point;
        if (dist > MaximumRange)
        {
            var dir = (point - caster.Pos).Normalized;
            dest = caster.Pos + dir * (MaximumRange*.8f);
        }
        if (!DestinationAllowed(dest))
        {
            // 深度回推: 沿来路找最近可行落点, 全程不可走则原位不动。
            Vec2 from=caster.Pos;
            float step=MathF.Max(caster.CollisionSize*.5f,8f);
            float total=Vec2.Dist(from,dest);
            if(total<=0)return;
            int steps=Math.Max(1,(int)(total/step));
            Vec2 found=default;bool ok=false;
            for(int i=steps-1;i>=0;i--)
            {
                Vec2 candidate=from+(dest-from)*(i*step/total);
                if(i==0||DestinationAllowed(candidate)){found=candidate;ok=true;break;}
            }
            if(!ok)return;
            dest=found;
        }
        {}
        // 4ABE80 submits CUnit+180 placement, then emits target-lost and
        // reposition notifications. A normal collision move omits both the
        // legal landing search and the shared teleport observation.
        caster.World.SetUnitPosition(caster,dest);
        caster.Transform.MarkWriter("blink");
    }
}
