using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Acoi claims a reciprocal partner; the moving member creates the result.</summary>


public sealed class RuntimeCoupleAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal UnitLegacy Partner
    {
        get => CoupleSystem.Partner(this);
        private set => CoupleSystem.SetPartner(this, value);
    }
    internal bool OrderSeen
    {
        get => CoupleSystem.OrderSeen(this);
        private set => CoupleSystem.SetOrderSeen(this, value);
    }
    internal RuntimeCoupleAbility MateAbility
    {
        get => CoupleSystem.Mate(this);
        set => CoupleSystem.SetMate(this, value);
    }
    internal bool Releasing
    {
        get => CoupleSystem.Releasing(this);
        set => CoupleSystem.SetReleasing(this, value);
    }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public void RefreshCoupleData()=>OrderId="coupleinstant";
    public override void OnLevelUp()=>RefreshCoupleData();
    public override void OnLevelDown()=>RefreshCoupleData();
    public string PartnerType=>RuntimeAbilityNumbers.ReadString(ObjectData,"DataA",Math.Max(1,Level)).Trim();
    public string ResultType=>RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",Math.Max(1,Level)).Trim();
    public bool MovingMember=>RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",Math.Max(1,Level),0)!=0;
    public bool WaitForOrderCompletion=>!MovingMember&&Partner!=null;
    public void OnCastOrderEnded(bool interrupted){if(Partner!=null)Release();}
    public override int ResolveCastOrderId(int requested)=>requested==0?0xd021c:requested;
    public override bool CheckCastOrder(int order)=>order is 0xd021b or 0xd021c;
    RuntimeCoupleAbility FindMate(UnitLegacy unit)=>unit?.Abilities.OfType<RuntimeCoupleAbility>()
        .FirstOrDefault(a=>a.PartnerType==Owner.TypeId&&a.ResultType==ResultType);
    internal bool Legal(UnitLegacy unit)
    {
        if(Owner?.Alive!=true||Owner.Removed||IsDisabled||Level<1||objects.Get(ResultType)==null
            ||unit==null||unit==Owner||!unit.Alive||unit.Removed||unit.Hidden
            ||unit.PlayerId!=Owner.PlayerId||unit.TypeId!=PartnerType||unit.IsIllusion
            ||unit.State.Paused||unit.State.Stunned||unit.State.Sleeping)return false;
        var mate=FindMate(unit);
        return mate!=null&&!mate.IsDisabled&&mate.Level>0
            &&(mate.Partner==null||mate.Partner==Owner)
            &&(Partner==null||Partner==unit)
            &&(mate.Partner==Owner||mate.CdRemaining<=0);
    }
    public UnitLegacy FindPartner()=>Partner!=null?(Legal(Partner)?Partner:null):RuntimeSpatialUnitQuery.Around(Owner?.World,Owner?.Pos??default,GetLevelFloat("Area",fallback:900))
        .Where(Legal).Where(u=>Vec2.Dist(Owner.Pos,u.Pos)<=GetLevelFloat("Area",fallback:900))
        .OrderBy(u=>Vec2.Dist(Owner.Pos,u.Pos)).ThenBy(u=>u.SimulationId).FirstOrDefault();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null?FindPartner()!=null:Legal(target);
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>base.CheckCanUse(target,point)
        &&(target==null?FindPartner()!=null:Legal(target));
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>CheckCanUse(target,point);
    public override UnitLegacy ResolveCastApproachTarget(UnitLegacy target,Vec2 point)
    {
        UnitLegacy partner=target??FindPartner();
        if(!Legal(partner))return null;
        OrderSeen=true;
        if(Partner==null)
        {
            Partner=partner;MateAbility=FindMate(partner);
            MateAbility.Partner=Owner;MateAbility.MateAbility=this;
        }
        // DataB=0 is the waiting member; its Rng is authored as 99999.
        // DataB=1 has Rng=0 and uses CastOrder's actual contact approach.
        return partner;
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)=>CoupleAbilitySystem.OnEffect(this,target,point);

    internal void ClearPair()
    {
        var mate=MateAbility;Partner=null;MateAbility=null;OrderSeen=false;
        if(mate?.MateAbility==this){mate.MateAbility=null;mate.Partner=null;mate.OrderSeen=false;}
    }
    internal void Release()
    {
        if(Releasing)return;Releasing=true;
        var partner=Partner;var mate=MateAbility;ClearPair();
        if(partner?.Current is CastOrder order&&order.Ability==mate)partner.CancelOrders();
        Releasing=false;
    }
    public override void OnDeath()=>Release();
    public override void OnRemove()=>Release();
    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {target=FindPartner();point=target?.Pos??Owner.Pos;return target!=null&&CheckCanUse(target,point);}
}
