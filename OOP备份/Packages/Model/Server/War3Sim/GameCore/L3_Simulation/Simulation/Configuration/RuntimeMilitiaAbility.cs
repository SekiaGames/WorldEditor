using System;
using System.Linq;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;



public sealed class RuntimeMilitiaAbility(War3ObjectData objects) : Ability
{
    public override string Name=>"战斗号召";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    internal War3ObjectData Objects=>objects;
    public string NormalForm=>GetLevelString("DataA");
    public string MilitiaForm=>GetLevelString("DataB");
    public bool IsPeasant=>Owner?.TypeId==NormalForm;
    public bool IsMilitia=>Owner?.TypeId==MilitiaForm;
    public override void OnAdd()=>MilitiaSystem.SyncOrder(this);
    public override void OnSpawn()=>MilitiaSystem.SyncOrder(this);
    public override void OnSetUnitType()=>MilitiaSystem.SyncOrder(this);
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:IsMilitia?852073:852072;
    public override bool CheckCastOrder(int order)=>order is 852071 or 852072
        ?IsPeasant:order is 852073 or 852651&&IsMilitia;
    public UnitLegacy FindHall()=>MilitiaSystem.FindHall(this);
    public bool CanUseHall(UnitLegacy hall)=>MilitiaSystem.CanUseHall(this,hall);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null||CanUseHall(target);
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>base.CheckCanUse(null,point)
        &&MilitiaSystem.HasUsableHall(this,target);
    public bool Issue(bool militia,UnitLegacy hall=null)=>MilitiaSystem.Issue(this,militia,hall);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>Issue(!IsMilitia,target);
    public bool Convert(bool militia)=>MilitiaSystem.Convert(this,militia);


    public sealed class MilitiaLifetime : Buff
{
    readonly War3ObjectData _objects;
    readonly string _normal;
    readonly string _militia;
    public MilitiaLifetime(War3ObjectData objects,string normal,string militia) { _objects=objects; _normal=normal; _militia=militia; _magic=false; }
    internal War3ObjectData Objects=>_objects;
    internal string NormalForm=>_normal;
    internal string MilitiaForm=>_militia;

        public override bool ShowsDurationBar=>true;
        public override string Name=>"民兵";
        public override bool AutoDispel=>false;
        protected override void OnBuffAdd() { }
        protected override void OnBuffRemove()=>MilitiaSystem.OnLifetimeRemoved(this);
    }
}



public sealed class RuntimeCallToArmsAbility : Ability
{
    public override string Name=>"战斗号召";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active {get;internal set;}
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:Active?852083:852082;
    public override bool CheckCastOrder(int order)=>order==852082?!Active:order==852083&&Active;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>Request(!Active);
    public bool Request(bool militia)=>MilitiaSystem.Request(this,militia);
    internal bool AnyMilitiaOrPending()=>MilitiaSystem.AnyMilitiaOrPending(this);
}



public sealed class MilitiaTravelOrder : COrder
{
    internal MovementExecution mover;
    internal CPathingFootprint footprint;
    public RuntimeMilitiaAbility Ability{get;}
    public UnitLegacy Hall{get;}
    public bool ToMilitia{get;}
    public MilitiaTravelOrder(RuntimeMilitiaAbility ability,UnitLegacy hall,bool militia)
    {
        Ability=ability;Hall=hall;ToMilitia=militia;
        JassOrderId=militia?852071:852651;
    }
}
