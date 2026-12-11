using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Acar owns capacity and passenger slots; its unit command unloads one passenger.</summary>


public class RuntimeCargoHoldAbility : Ability
{
    TargetFlags _allowedTargets;
    int _capacity;
    float _loadRadius;
    float _loadRange;
    float _unloadInterval;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    UnitCargoHoldData Data=>Owner?.EcsUnit?.GetComponent<UnitCargoHoldData>();
    public int Capacity=>Data?.Capacity??_capacity;
    public float LoadRadius=>Data?.LoadRadius??_loadRadius;
    public float LoadRange=>Data?.LoadRange??_loadRange;
    public float UnloadInterval=>Data?.UnloadInterval??_unloadInterval;
    public TargetFlags AllowedTargets=>Data?.AllowedTargets??_allowedTargets;
    internal int RawCapacity=>_capacity;
    internal float RawLoadRadius=>_loadRadius;
    internal float RawLoadRange=>_loadRange;
    internal float RawUnloadInterval=>_unloadInterval;
    internal TargetFlags RawAllowedTargets=>_allowedTargets;
    public bool CanLoad(UnitLegacy candidate,int usedCargo)=>UnitCargoHoldOps.Cost(candidate)>=0
        &&usedCargo+UnitCargoHoldOps.Cost(candidate)<=Capacity;
    public UnitCargoHoldData Transport
    {
        get
        {
            if(Owner==null)return null;
            UnitCargoHoldData cargo=War3UnitBridge.GetOrAddCargoHold(Owner);
            if(cargo==null)return null;
            cargo.Capacity=Capacity;cargo.LoadRange=LoadRange;cargo.LoadRadius=LoadRadius;
            cargo.UnloadInterval=UnloadInterval;
            cargo.Carrier=Owner;
            return cargo;
        }
    }
    bool MatchesConfiguredPassengerType(UnitLegacy candidate)
    {
        // Native 4a1c60 compares Abtl.UnitID with the passenger rawcode. This
        // gate belongs to shared smart/Load admission too, not only the Battle
        // Stations button's nearby-worker enumeration. Ordinary cargo holds
        // without Abtl retain their normal Targets-based admission.
        var stations=Owner?.GetAbility<RuntimeBattleStationsAbility>();
        return stations==null||stations.CanEnter(candidate);
    }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool CheckConfiguredTarget(UnitLegacy target)=>true; // hidden own passenger is legal
    public override bool CheckCastOrder(int id)=>id is 0 or 852047;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>!IsDisabled&&Owner?.Alive==true
        &&CheckTarget(target,point);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target!=null
        &&Transport?.Passengers.Contains(target)==true;
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int orderId)=>
        new TransportUnloadOrder(Transport,target,Owner.Pos);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>UnitCargoHoldOps.QueueUnload(Transport,target,Owner.Pos);
    public virtual void RefreshCargoHoldData()
    {
        int level=Math.Max(1,Level);
        _capacity=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        _loadRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Area",level,250));
        _loadRange=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Rng",level,160));
        _unloadInterval=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,.5f));
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)_allowedTargets=TargetFlags.Ground|TargetFlags.Ally
            |TargetFlags.Player|TargetFlags.Alive|TargetFlags.Vulnerable|TargetFlags.Invulnerable|TargetFlags.NonSapper;
        Unit unit=Owner?.EcsUnit;
        if(unit!=null)
        {
            UnitCargoHoldData data=unit.GetComponent<UnitCargoHoldData>()??unit.AddComponent<UnitCargoHoldData>();
            data.Capacity=_capacity;data.LoadRadius=_loadRadius;data.LoadRange=_loadRange;
            data.UnloadInterval=_unloadInterval;data.AllowedTargets=_allowedTargets;
        }
        OrderId="unload";
        if(Owner!=null)_=Transport;
    }
    public override void OnAdd() { RefreshCargoHoldData(); }
    public override void OnRemove() { if(Owner.CargoHold.Entity!=null)UnitCargoHoldOps.ReleaseAll(Owner.CargoHold.Entity,Owner);Owner.CargoHold=default; }
    public override void OnLevelUp()=>RefreshCargoHoldData();
    public override void OnLevelDown()=>RefreshCargoHoldData();
}

/// <summary>Abun is the bunker subclass of CargoHold, not a load/drop spell.</summary>



public sealed class RuntimeCargoLoadAbility : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool IsPassive=>false;
    UnitCargoHoldData Hold=>Owner?.GetAbility<RuntimeCargoHoldAbility>()?.Transport;
    public override void OnAdd()=>OrderId="load";
    public override bool CheckCastOrder(int id)=>id is 0 or 851971 or 852046;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>!IsDisabled&&Hold!=null&&UnitCargoHoldOps.CanAccept(Hold,target);
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>CheckTarget(target,point);
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int id)=>new TransportLoadOrder(Hold,target,false,u=>UnitCargoHoldOps.RequestPickup(Hold,u));
}



public sealed class RuntimeCargoDropAbility(bool instant=false) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>instant?AbilityTargetMode.None:AbilityTargetMode.Point;
    public override bool IsPassive=>false;
    UnitCargoHoldData Hold=>Owner?.GetAbility<RuntimeCargoHoldAbility>()?.Transport;
    public override void OnAdd()=>OrderId=instant?"unloadallinstant":"unloadall";
    public override bool CheckConfiguredTarget(UnitLegacy target)=>true;
    public override bool CheckCastOrder(int id)=>id==0||id==(instant?852049:852048);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>!IsDisabled&&Owner?.Alive==true
        &&target==null&&Hold?.Passengers.Count>0;
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int id)=>new TransportUnloadOrder(Hold,null,
        instant?Owner.Pos:point,all:true,instant:instant);
}
