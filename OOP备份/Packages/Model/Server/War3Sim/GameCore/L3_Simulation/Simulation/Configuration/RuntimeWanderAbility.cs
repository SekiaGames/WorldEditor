using System;
using ET.StandalonePathing.Sim;

namespace ET.OpenWC3.Game;

/// <summary>CAbilityWander (Awan), installed only on units actually owning it.</summary>
/// <remarks>Native 0x6f6608c0 notifies existing abilities; it does not install
/// Awan on canFlee units. Wander's +0xc4/+0xc8 notification slots are no-ops.</remarks>


public sealed class RuntimeWanderAbility : Ability
{
        bool _armed;
    float _remaining;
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
    void CancelTimer(){_armed=false;_remaining=0;}

    bool CanMoveAutonomously=>Owner?.World!=null&&!Owner.NativeDeadOrRemoved100
        &&!IsDisabled&&!IsRuntimeLocked&&(!Learnable||Level>0)&&Owner.CanMove&&!Owner.Snared
        &&Owner.TransportUnit==null&&!Owner.State.Paused&&!Owner.Stunned
        &&!Owner.State.Sleeping&&!Owner.State.Channeling;

    // Native unit +5c bit20000000 and +200 distinguish airborne from snared
    // flyers (also used by native camp-strength classification).
    bool Airborne=>Owner.MovementType==MovementType.Fly&&!Owner.Snared;

    public override void OnTick(float dt)
    {
        if(!CanMoveAutonomously||!Owner.HasOrders||Owner.Orders.Queue.Count!=0
            ||Owner.Current is not (null or COrder {Field24:851972}))
        {CancelTimer();return;}
        if(!_armed)
        {
            // 57d920: grounded 5..10 seconds on the global native stream;
            // airborne .01 seconds without consuming that random draw.
            _remaining=Airborne ? .01f : Owner.World.ScriptRandom.GetReal(5,10);
            _armed=true;
            return;
        }
        _remaining-=dt;
        if(_remaining>0)return;
        CancelTimer();
        var random=Owner.World.ScriptRandom.Stream(8);
        float half=Airborne?1000:250;
        Vec2 point=new(
            Offset(Owner.Pos.X,half,random.NextUnit()),
            Offset(Owner.Pos.Y,half,random.NextUnit()));
        var bounds=Owner.World.PlayableBounds;
        point=new(Math.Clamp(point.X,bounds.Min.X,bounds.Max.X),
            Math.Clamp(point.Y,bounds.Min.Y,bounds.Max.Y));
        // 592c90 -> 67e640(d0012) -> 662bf0. Ordinary movement/pathing owns
        // collision and order completion; do not teleport or move every tick.
        Owner.Orders.Issue(new COrderPoint(point,851986,Owner.PlayerId));
    }

    static float Offset(float center,float half,float fraction)=>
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
