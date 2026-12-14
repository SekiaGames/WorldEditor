using System;
using System.Collections.Generic;
namespace ET.OpenWC3;

public enum ConstructionStyle
{
    Human,
    Orc,
    Undead,
    NightElf,
    Neutral,
}

// Authoritative construction state shared by player, AI and JASS creation paths.
// The foundation starts at 10% life, owns the construction event lifecycle and
// models the four melee worker relationships used by Game.dll.


public sealed class ConstructionProgress : Ability
{


    internal void ApplyOnSpawn()
    {
        EnsureState();
                Owner.Life=Math.Max(1,Owner.MaxLife*_startLifeFraction);
                _lifeProgressRatio=0;
                SetConstructionDisabled(true);
                if(_style is ConstructionStyle.Orc or ConstructionStyle.NightElf)
                    StoreWorkerInside();
                Fire(GameEvent.UnitConstructStart);
    }

    public override string Name=>"Construction";
    float SeedDuration { get; set; }
    readonly UnitLegacy _initialWorkerFallback;
    readonly ConstructionStyle _styleFallback;
    readonly Action<UnitLegacy,bool> _completedOrCancelled;
    readonly float _startLifeFractionFallback;
    int _baseGoldCostFallback;
    int _baseLumberCostFallback;
    ConstructionStyle _style => State()?.Style ?? _styleFallback;
    float _startLifeFraction => State()?.StartLifeFraction ?? _startLifeFractionFallback;
    UnitLegacy _initialWorker => State()?.InitialWorker ?? _initialWorkerFallback;

    War3ConstructionState State()
        =>Owner?.EcsUnit?.GetComponent<War3ConstructionState>();

    internal War3ConstructionState EnsureState()
    {
        War3ConstructionState state=State();
        if(state!=null)return state;
        state=Owner?.EcsUnit?.EnsureConstructionState();
        if(state==null)return null;
        state.Duration=SeedDuration;
        if(!state.SeedInitialized)
        {
            state.Style=_styleFallback;
            state.StartLifeFraction=_startLifeFractionFallback;
            state.InitialWorker=_initialWorkerFallback;
            state.BaseGoldCost=_baseGoldCostFallback;
            state.BaseLumberCost=_baseLumberCostFallback;
            state.SeedInitialized=true;
        }
        if(_initialWorker!=null)state.ActiveWorkers.Add(_initialWorker);
        return state;
    }

    float _duration
    {
        get =>State() is { } state ? state.Duration : SeedDuration;
        set { if(State() is { } state)state.Duration=value; else SeedDuration=value; }
    }
    float _elapsed
    {
        get =>State()?.Elapsed??0;
        set { if(State() is { } state)state.Elapsed=value; }
    }
    float _lifeProgressRatio
    {
        get =>State()?.LifeProgressRatio??0;
        set { if(State() is { } state)state.LifeProgressRatio=value; }
    }
    float _buildFractionLast
    {
        get =>State()?.BuildFractionLast??0;
        set { if(State() is { } state)state.BuildFractionLast=value; }
    }
    float _accGoldFrac
    {
        get =>State()?.AccGoldFraction??0;
        set { if(State() is { } state)state.AccGoldFraction=value; }
    }
    float _accLumberFrac
    {
        get =>State()?.AccLumberFraction??0;
        set { if(State() is { } state)state.AccLumberFraction=value; }
    }
    int _pendingExtraGold
    {
        get =>State()?.PendingExtraGold??0;
        set { if(State() is { } state)state.PendingExtraGold=value; }
    }
    int _pendingExtraLumber
    {
        get =>State()?.PendingExtraLumber??0;
        set { if(State() is { } state)state.PendingExtraLumber=value; }
    }
    internal bool _finished
    {
        get =>State()?.Finished??false;
        set { if(State() is { } state)state.Finished=value; }
    }
    bool _cancelled
    {
        get =>State()?.Cancelled??false;
        set { if(State() is { } state)state.Cancelled=value; }
    }
    bool _workerStored
    {
        get =>State()?.WorkerStored??false;
        set { if(State() is { } state)state.WorkerStored=value; }
    }
    bool _workerWasPaused
    {
        get =>State()?.WorkerWasPaused??false;
        set { if(State() is { } state)state.WorkerWasPaused=value; }
    }
    bool _workerWasInvulnerable
    {
        get =>State()?.WorkerWasInvulnerable??false;
        set { if(State() is { } state)state.WorkerWasInvulnerable=value; }
    }
    bool _workerWasUntargetable
    {
        get =>State()?.WorkerWasUntargetable??false;
        set { if(State() is { } state)state.WorkerWasUntargetable=value; }
    }
    bool _workerPathingEnabled
    {
        get =>State()?.WorkerPathingEnabled??false;
        set { if(State() is { } state)state.WorkerPathingEnabled=value; }
    }
    [StaticField]
    static readonly List<UnitLegacy> _emptyActiveWorkers=new();
    List<UnitLegacy> ActiveWorkerList =>State()?.ActiveWorkers??_emptyActiveWorkers;
    internal float Elapsed { get => _elapsed; set => _elapsed = value; }
    internal float Duration { get => _duration; set => _duration = value; }
    internal float BuildFractionLast { get => _buildFractionLast; set => _buildFractionLast = value; }
    internal int PendingExtraGold { get => _pendingExtraGold; set => _pendingExtraGold = value; }
    internal int PendingExtraLumber { get => _pendingExtraLumber; set => _pendingExtraLumber = value; }
    internal float AccGoldFraction { get => _accGoldFrac; set => _accGoldFrac = value; }
    internal float AccLumberFraction { get => _accLumberFrac; set => _accLumberFrac = value; }
    internal List<UnitLegacy> ActiveWorkers => ActiveWorkerList;
    internal bool Finished => _finished;
    internal bool Cancelled => _cancelled;

    public ConstructionProgress(float duration,UnitLegacy worker=null,
        ConstructionStyle style=ConstructionStyle.Neutral,
        Action<UnitLegacy,bool> completedOrCancelled=null,float startLifeFraction=.1f)
    {
        SeedDuration=Math.Max(World.TickSeconds,duration);
        _initialWorkerFallback=worker;
        _styleFallback=style;
        _completedOrCancelled=completedOrCancelled;
        _startLifeFractionFallback=Math.Clamp(startLifeFraction,0.01f,1f);
    }

    public int Percent=>Math.Clamp((int)MathF.Floor(_elapsed/_duration*100f),0,100);
    public bool IsPaused=>!CanAdvance();
    public UnitLegacy Worker=>ActiveWorkerList.Count>0?ActiveWorkerList[0]:_initialWorker;
    public int WorkerCount=>ActiveWorkerList.Count;
    public ConstructionStyle Style=>_style;
    // 多农民加速建造的资源扣除回调: (playerId, gold, lumber) -> 是否扣除成功
    // 由游戏层注入; 未注入时不扣除资源 (兼容测试代码)
    public Func<int,int,int,bool> TrySpendResources { get; set; }
    // 建筑原始成本 (金/木), 用于计算额外农民的 15% 加价
    public int BaseGoldCost
    {
        get => State() is { } state ? state.BaseGoldCost : _baseGoldCostFallback;
        set { if(State() is { } state)state.BaseGoldCost=value; else _baseGoldCostFallback=value; }
    }
    public int BaseLumberCost
    {
        get => State() is { } state ? state.BaseLumberCost : _baseLumberCostFallback;
        set { if(State() is { } state)state.BaseLumberCost=value; else _baseLumberCostFallback=value; }
    }


    public bool IsFinished=>_finished;
    public bool IsConstructing=>!_finished&&!_cancelled;


    /// <summary>Rescales total and elapsed time together, preserving current progress.</summary>
    public void ScaleDuration(float factor)
    {
        if(_finished||_cancelled||factor<=0||MathF.Abs(factor-1f)<.0001f)return;
        float ratio=Math.Clamp(_elapsed/_duration,0,1);
        _duration=Math.Max(World.TickSeconds,_duration*factor);
        _elapsed=_duration*ratio;
    }

    internal void AdvanceConstructionLife(float ratio)
    {
        ratio=Math.Clamp(ratio,0,1);
        if(ratio>_lifeProgressRatio)
            Owner.Life=Math.Min(Owner.MaxLife,Math.Max(1,Owner.Life
                +Owner.MaxLife*(1f-_startLifeFraction)
                    *(ratio-_lifeProgressRatio)));
        else if(ratio<_lifeProgressRatio)
            Owner.Life=Math.Min(Owner.Life,Owner.MaxLife*(_startLifeFraction
                +(1f-_startLifeFraction)*ratio));
        _lifeProgressRatio=ratio;
    }

    // Game.dll's ordinary kill chain does not dispatch CUnitConstructCancelEventData.
    // Death still releases the stored worker and construction locks, but unlike an
    // explicit player cancellation it must not refund or emit UnitConstructCancel.



    internal void Finish()
    {
        if(_finished||_cancelled)return;
        _finished=true;
        SetConstructionDisabled(false);
        ReleaseOrConsumeWorker();
        _completedOrCancelled?.Invoke(Owner,true);
        Fire(GameEvent.UnitConstructFinish);
        Owner.RemoveAbility(this);
    }
    internal void Cancel()=>Stop(notifyCancellation:true);

    internal void Stop(bool notifyCancellation)
    {
        if(_finished||_cancelled||Owner?.World==null)return;
        _cancelled=true;
        SetConstructionDisabled(false);
        RestoreStoredWorker();
        if(!notifyCancellation)return;
        _completedOrCancelled?.Invoke(Owner,false);
        Fire(GameEvent.UnitConstructCancel);
    }

    public bool CancelConstruction()
    {
        if(_finished||_cancelled||Owner?.World==null)return false;
        Cancel();
        Owner.World.RemoveUnitSilent(Owner);
        return true;
    }

    internal bool CanAdvance()
    {
        var abilities=Owner?.Abilities.Items;
        for(int i=0;abilities!=null&&i<abilities.Count;i++)
            if(abilities[i].PausesConstruction)return false;
        if(_style!=ConstructionStyle.Human)return true;
        foreach(var w in ActiveWorkerList)
        {
            if(w?.Alive==true&&!w.Removed
                &&w.Current is ConstructionWorkOrder work
                &&ReferenceEquals(work.Structure,Owner))return true;
        }
        return false;
    }

    public bool TryAttachWorker(UnitLegacy worker)
    {
        if(_finished||_cancelled||_style!=ConstructionStyle.Human
            ||worker?.Alive!=true||worker.Removed||worker.PlayerId!=Owner.PlayerId)
            return false;
        if(ActiveWorkerList.Contains(worker))return true;
        // 额外农民加入: 记录待扣资源 (按建造进度慢慢扣, 不是加入时一次性扣)
        if(ActiveWorkerList.Count>0)
        {
            _pendingExtraGold+=Math.Max(1,(int)MathF.Round(BaseGoldCost*0.15f));
            _pendingExtraLumber+=Math.Max(1,(int)MathF.Round(BaseLumberCost*0.15f));
        }
        ActiveWorkerList.Add(worker);
        return true;
    }

    public void DetachWorker(UnitLegacy worker)
    {
        ActiveWorkerList.Remove(worker);
    }

    void StoreWorkerInside()
    {
        UnitLegacy worker=_initialWorker;
        if(_workerStored||worker?.World==null)return;
        _workerStored=true;
        _workerWasPaused=worker.State.Paused;
        _workerWasInvulnerable=worker.Invulnerable;
        _workerWasUntargetable=worker.Untargetable;
        _workerPathingEnabled=worker.PathingEnabled;
        worker.Hidden=true;
        worker.State.Paused=true;
        worker.Invulnerable=true;
        worker.Untargetable=true;
        // 5268a0 -> 67ee80 hides/unlinks the worker; it does not invoke
        // SetUnitPathing(false). That API clears the route query mask, so
        // reusing it here makes the later exit search ignore the foundation.
        // Hidden already detached spatial registration. Keep the masks intact
        // while suspending registration for the stored-worker lifetime.
        worker.PathingEnabled=false;
        worker.Pos=Owner.Pos;
    }

    void ReleaseOrConsumeWorker()
    {
        if(!_workerStored)
        {
            ReleaseUnstoredBuilderFromFootprint();
            return;
        }
        bool consumes=_style==ConstructionStyle.NightElf
            &&Owner.Is(Classification.Ancient);
        if(consumes)
        {
            _initialWorker.World?.RemoveUnitSilent(_initialWorker);
            _workerStored=false;
            return;
        }
        RestoreStoredWorker();
    }

    // 与 RestoreStoredWorker 同一 549670->650cb0(worker, worker rawcode,
    // worker 当前位置, null, 0) 搜索语义; 只在建造者确实被静态 footprint
    // 盖住时才移出, 在建筑外敲打的建造者保持不动。
    void ReleaseUnstoredBuilderFromFootprint()
    {
        UnitLegacy worker=_initialWorker;
        if(worker?.World?.PathingMap is not { } map)return;
        if(worker.IsBuilding||worker.PathingTexture!=null)return;
        if(!map.IsFootprintBlocked(map.CellX(worker.Pos.X),map.CellY(worker.Pos.Y),
                worker.MovementType,worker.CollisionSize,worker))return;
        Vec2 previous=worker.Pos;
        Vec2 placement=map.ResolveStoredWorkerExit(worker,out _,out _);
        {}
        worker.Pos=placement;
        {}
    }

    void RestoreStoredWorker()
    {
        UnitLegacy worker=_initialWorker;
        if(!_workerStored||worker==null)return;
        _workerStored=false;
        worker.Hidden=false;
        worker.State.Paused=_workerWasPaused;
        worker.Invulnerable=_workerWasInvulnerable;
        worker.Untargetable=_workerWasUntargetable;
        if(worker.World!=null)
        {
            // 5264e0 -> 549670 -> 650cb0(worker, worker rawcode, current
            // position, null, 0), then +180 with correction = !found.
            bool producerFound=false, correctionFound=false;
            Vec2 previous=worker.Pos;
            // 549670 calls 650cb0 for every stored worker, including custom
            // flying/sea builders. Skipping them leaves e.g. Circle TD's u019
            // at the structure centre after both completion and cancellation.
            Vec2 placement=!worker.IsBuilding && worker.PathingTexture==null && worker.World.PathingMap!=null
                ?worker.World.PathingMap.ResolveStoredWorkerExit(worker,out producerFound,out correctionFound)
                :previous;
            {}
            worker.Pos=placement;
            {}
            worker.PathingEnabled=_workerPathingEnabled;
            worker.World.RefreshUnitSpatialVisibility(worker);
        }
    }

    void SetConstructionDisabled(bool disabled)
    {
        foreach(Ability ability in Owner.Abilities.Snapshot())
        {
            if(ReferenceEquals(ability,this))continue;
            if(disabled)ability.Disable(AbilityDisableType.Construction);
            else ability.Enable(AbilityDisableType.Construction);
        }
    }

    void Fire(GameEvent gameEvent)
    {
        if(Owner?.World==null)return;
        var context=new EventContext
        {
            Event=gameEvent,
            Source=Owner,
            Target=Owner,
            TriggerUnit=Owner,
            TriggerPlayerId=Owner.PlayerId
        };
        if(gameEvent==GameEvent.UnitConstructStart)context.ConstructingStructure=Owner;
        else if(gameEvent==GameEvent.UnitConstructFinish)context.ConstructedStructure=Owner;
        else context.CancelledStructure=Owner;
        EventBus.Fire(Owner.World, context);
    }
}
