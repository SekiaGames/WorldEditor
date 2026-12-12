using System;
using System.Linq;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;



public sealed class RuntimeMilitiaAbility(War3ObjectData objects) : Ability
{
    public override string Name=>"战斗号召";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public string NormalForm=>GetLevelString("DataA");
    public string MilitiaForm=>GetLevelString("DataB");
    public bool IsPeasant=>Owner?.TypeId==NormalForm;
    public bool IsMilitia=>Owner?.TypeId==MilitiaForm;
    void SyncOrder()
    {
        OrderId=IsMilitia?"militiaoff":"militia";
        // Native 624a20 disables work abilities in addition to changing type;
        // hpea and hmil intentionally share Ahar/Ahrp and the Builds list.
        foreach(Ability ability in Owner.Abilities)
            if(ability is RuntimeHarvestAbility or RuntimeRepairAbility)
            {
                if(IsMilitia)ability.Disable(AbilityDisableType.Militia);
                else ability.Enable(AbilityDisableType.Militia);
            }
    }
    public override void OnAdd()=>SyncOrder();
    public override void OnSpawn()=>SyncOrder();
    public override void OnSetUnitType()=>SyncOrder();
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:IsMilitia?852073:852072;
    public override bool CheckCastOrder(int order)=>order is 852071 or 852072
        ?IsPeasant:order is 852073 or 852651&&IsMilitia;
    public UnitLegacy FindHall()=>Owner?.World?.UnitsForPlayer(Owner.PlayerId).Where(hall=>CanUseHall(hall))
        .OrderBy(hall=>Vec2.Dist(Owner.Pos,hall.Pos)).FirstOrDefault();
    public bool CanUseHall(UnitLegacy hall)=>hall?.Alive==true&&!hall.Removed
        &&hall.PlayerId==Owner.PlayerId&&hall.GetAbility<RuntimeCallToArmsAbility>() is { IsDisabled:false }
        &&hall.GetAbility<ConstructionProgress>()==null;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null||CanUseHall(target);
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>base.CheckCanUse(null,point)
        &&(target==null?FindHall()!=null:CanUseHall(target));
    public bool Issue(bool militia,UnitLegacy hall=null)
    {
        hall??=FindHall();
        if(IsDisabled||Owner?.Alive!=true||Owner.Removed||Owner.Silenced
            ||!CanUseHall(hall))return false;
        if(!militia&&IsPeasant&&Owner.Current is MilitiaTravelOrder travel
            &&ReferenceEquals(travel.Ability,this)&&ReferenceEquals(travel.Hall,hall))
        {
            Owner.CancelOrders();
            return true;
        }
        if(militia?!IsPeasant:!IsMilitia)return false;
        if(!militia)
        {
            return Convert(false);
        }
        // 6111c0 installs the hall movement/action immediately. Harvest is a
        // persistent order, so appending behind it can postpone the bell forever.
        if(Owner.Current is MilitiaTravelOrder pending&&ReferenceEquals(pending.Ability,this)
            &&ReferenceEquals(pending.Hall,hall))return true;
        Owner.Issue(new MilitiaTravelOrder(this,hall,militia));
        return true;
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)=>Issue(!IsMilitia,target);
    public bool Convert(bool militia)
    {
        if(Owner?.Alive!=true||Owner.Removed)return false;
        if(militia)
        {
            if(IsMilitia||!ET.OpenWC3.Game.UnitFactory.Transform(objects,Owner,MilitiaForm))return false;
            Owner.AddAbility(new MilitiaLifetime(objects,NormalForm,MilitiaForm)
                {Duration=Math.Max(0,GetLevelFloat("Dur")),SourceAbility=this});
        }
        else
        {
            if(Owner.GetAbility<MilitiaLifetime>() is {} lifetime)Owner.RemoveAbility(lifetime);
            else if(IsMilitia&&!ET.OpenWC3.Game.UnitFactory.Transform(objects,Owner,NormalForm))return false;
        }
        SyncOrder();
        return true;
    }


    public sealed class MilitiaLifetime : Buff
{
    readonly War3ObjectData _objects;
    readonly string _normal;
    readonly string _militia;
    public MilitiaLifetime(War3ObjectData objects,string normal,string militia) { _objects=objects; _normal=normal; _militia=militia; _magic=false; }

        public override bool ShowsDurationBar=>true;
        public override string Name=>"民兵";
        public override bool AutoDispel=>false;
        protected override void OnBuffAdd() { }
        protected override void OnBuffRemove()
        {if(Owner.Alive&&!Owner.Removed&&Owner.TypeId==_militia)ET.OpenWC3.Game.UnitFactory.Transform(_objects,Owner,_normal);}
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
    public bool Request(bool militia)
    {
        if(IsDisabled||Owner?.Alive!=true||Owner.Removed||militia==Active)return false;
        Active=militia;OrderId=Active?"townbelloff":"townbellon";
        if(militia)
            EventBus.Fire(Owner.World, new EventContext{Event=GameEvent.AbilityEffectSound,
                Source=Owner,TriggerUnit=Owner,TriggerPlayerId=Owner.PlayerId,Ability=this});
        // ★ 一次号召 = 一个 AoE 结算, 所有命中农民同时收到命令。
        //   旧写法在循环里调 worker.Issue(militia, this), 内部 FindHall() 对每个
        //   农民重扫全族单位列表 => N 个农民 O(N²), 而且逐个下发会让农民在
        //   相邻帧各自起动 —— 玩家看到的就是"一个一个上"。
        //   这里把大厅一次性传给每个农民, FindHall 不再执行, 同帧全部接受。
        float area=GetLevelFloat("Area");
        UnitLegacy hall=Owner;
        using var lease=RuntimeSpatialUnitQuery.RentAround(Owner.World,Owner.Pos,area);
        foreach(UnitLegacy unit in lease.Units)
            if(unit.Alive&&!unit.Removed&&unit.PlayerId==Owner.PlayerId
                &&Vec2.Dist(unit.Pos,Owner.Pos)<=area
                &&unit.GetAbility<RuntimeMilitiaAbility>() is {} worker)
                worker.Issue(militia,hall);
        return true;
    }
    internal bool AnyMilitiaOrPending()
    {
        foreach(UnitLegacy unit in Owner.World.UnitsForPlayer(Owner.PlayerId))
        {
            if(unit.PlayerId!=Owner.PlayerId||!unit.Alive||unit.Removed)continue;
            if(unit.GetAbility<RuntimeMilitiaAbility>()?.IsMilitia==true)return true;
            if(unit.Current is MilitiaTravelOrder)return true;
            foreach(COrder waiting in unit.Orders.Queue)
                if(waiting is MilitiaTravelOrder)return true;
        }
        return false;
    }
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
