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
    // 变身的唯一入口。原版 6F624A20 就是一次单位类型替换 + 工作技能禁用,
    // 由 Amic 的 AoE 结算在农民当前位置调用 —— 不存在"距离判定在转换内部"的写法。
    // 所以这里只做类型转换, 距离判定留给订单层(见 MilitiaTravelOrder.Execute),
    // 避免"移动刚好结束/被取消"这一帧与转换不同步。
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
            // 解除是「回到工人形态」的即时事实, 不需要走到大厅(原版 45 秒到期
            // 也是纯计时器)。这里直接转换并返回 true, 否则 JASS 的 militiaoff
            // 会让农民先跑去大厅再变回来 —— 玩家看到的就是"叫不停"。
            // 注意: 转换后不要再 Issue 一条跑动订单, 那会抢占农民当前行为。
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
        // 原版 45 秒到期时就地变回农民, 不要求回到大厅(计时器无位置条件)。
        // 手动解除(townbelloff)走同一入口, 见 Convert(false): 同样是即时事实。
        protected override void OnBuffRemove()
        {if(Owner.Alive&&!Owner.Removed&&Owner.TypeId==_militia)ET.OpenWC3.Game.UnitFactory.Transform(_objects,Owner,_normal);}
    }
}



public sealed class RuntimeCallToArmsAbility : Ability
{
    public override string Name=>"战斗号召";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active {get;private set;}
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:Active?852083:852082;
    public override bool CheckCastOrder(int order)=>order==852082?!Active:order==852083&&Active;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>Request(!Active);
    public bool Request(bool militia)
    {
        if(IsDisabled||Owner?.Alive!=true||Owner.Removed||militia==Active)return false;
        Active=militia;OrderId=Active?"townbelloff":"townbellon";
        // [Amic] Effectsound=TownHallCallToArms (HumanAbilityFunc.txt / War3Patch 同值),
        // 经 UI\SoundInfo\AbilitySounds.slk 映射到
        // Abilities\Spells\Human\CallToArms\HumanCallToArmsWhat1.wav。
        // Amic 走 IAbilityOrderBehavior -> CastOrder 直接 CreateBehavior, 绕开
        // CompleteCast, 所以不会派发 SpellCast/SpellEffect, 音频层收不到它。
        // 这里补派一条纯表现事件(不映射 JASS), 由 Lifecycle 交给 PlaySpellEffect
        // 复用同一套 Effectsound -> AbilitySounds 解析。
        // Effectsound 是技能级单值字段(数据里没有 Uneffectsound/反向字段), 本身
        // 不区分正反订单; 按语义只在号召方向播放, 解除方向静音 —— 若后续测得原版
        // 解除也发声, 去掉这里的 militia 判断即可。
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
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!Active)return;
        // Keep the bell active while workers are still approaching the hall,
        // including explicitly queued travel orders.
        if(AnyMilitiaOrPending())return;
        Active=false;OrderId="townbellon";
    }
    bool AnyMilitiaOrPending()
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
