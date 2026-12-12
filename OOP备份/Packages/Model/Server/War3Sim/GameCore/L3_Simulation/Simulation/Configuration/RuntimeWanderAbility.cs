using System;
using ET.StandalonePathing.Sim;

namespace ET.OpenWC3.Game;



public sealed class RuntimeWanderAbility : Ability
{
        internal bool Armed;
    internal float Remaining;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>false;
    public override bool TickRunsWhilePaused=>true;

    public override void OnAdd()
    {
        CancelTimer();
    }
    public override void OnSpawn()=>CancelTimer();
    public override void OnDisabledStateChanged()=>CancelTimer();
    public override void OnLevelUp()=>CancelTimer();
    public override void OnLevelDown()=>CancelTimer();
    public override void OnDeath(){CancelTimer();base.OnDeath();}
    public override void OnRemove()
    {
        CancelTimer();
        base.OnRemove();
    }
    public void OnOrderChanged()=>CancelTimer();
    internal void CancelTimer(){Armed=false;Remaining=0;}

    internal bool CanMoveAutonomously=>Owner?.World!=null&&!Owner.NativeDeadOrRemoved100
        &&!IsDisabled&&!IsRuntimeLocked&&(!Learnable||Level>0)&&Owner.CanMove&&!Owner.Snared
        &&Owner.TransportUnit==null&&!Owner.State.Paused&&!Owner.Stunned
        &&!Owner.State.Sleeping&&!Owner.State.Channeling;

    // Native unit +5c bit20000000 and +200 distinguish airborne from snared
    // flyers (also used by native camp-strength classification).
    internal bool Airborne=>Owner.MovementType==MovementType.Fly&&!Owner.Snared;

    internal static float Offset(float center,float half,float fraction)=>
        CantPathSearchPoint.NativeAdd(center,CantPathSearchPoint.NativeAdd(
            CantPathSearchPoint.NativeMultiply(fraction,half*2),-half));

    public override void OnDamaged(ref DamageData damage,float dealt)=>FleeFrom(damage.Source);
    public override void OnCombatAlarm(UnitLegacy attacker,UnitLegacy protectedUnit)=>FleeFrom(attacker);

    void FleeFrom(UnitLegacy attacker)
    {
        // 573840: canFlee, movement admission and pending-order gate. The
        // neutral-passive owner (15) is the explicit pending-order exception.
        if(attacker==null||!Owner.HasOrders||ReferenceEquals(attacker,Owner)||!CanMoveAutonomously
            ||!Owner.CanFlee||Owner.Current is CastOrder or COrder {Field24:851993}
            ||Owner.PlayerId!=15&&Owner.Orders.Queue.Count!=0)return;
        float dx=CantPathSearchPoint.NativeAdd(Owner.Pos.X,-attacker.Pos.X);
        float dy=CantPathSearchPoint.NativeAdd(Owner.Pos.Y,-attacker.Pos.Y);
        float dz=CantPathSearchPoint.NativeAdd(WorldHeight(Owner),-WorldHeight(attacker));
        float length=CantPathSearchPoint.NativeSqrt(CantPathSearchPoint.NativeAdd(
            CantPathSearchPoint.NativeAdd(CantPathSearchPoint.NativeMultiply(dx,dx),
                CantPathSearchPoint.NativeMultiply(dy,dy)),CantPathSearchPoint.NativeMultiply(dz,dz)));
        // Do not invent a random escape direction for coincident positions.
        if(MathF.Abs(length)<BitConverter.UInt32BitsToSingle(0x3456bf95))return;
        float scale=CantPathSearchPoint.NativeDivide(500,length);
        Vec2 point=new(
            CantPathSearchPoint.NativeAdd(Owner.Pos.X,CantPathSearchPoint.NativeMultiply(dx,scale)),
            CantPathSearchPoint.NativeAdd(Owner.Pos.Y,CantPathSearchPoint.NativeMultiply(dy,scale)));
        CancelTimer();
        Owner.Orders.Issue(new COrderPoint(point,851986,Owner.PlayerId));
    }

    static float WorldHeight(UnitLegacy unit)=>CantPathSearchPoint.NativeAdd(
        unit.World?.Terrain?.GetHeight(unit.Pos.X,unit.Pos.Y)??0,unit.FlyHeight);
}
