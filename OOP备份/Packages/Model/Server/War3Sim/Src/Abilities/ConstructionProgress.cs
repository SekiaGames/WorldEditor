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
    internal ConstructionStyle _style => State()?.Style ?? ConstructionStyle.Neutral;
    internal float _startLifeFraction => State()?.StartLifeFraction ?? .1f;
    internal UnitLegacy _initialWorker => State()?.InitialWorker;

    internal War3ConstructionState State() => Owner?.EcsUnit?.GetComponent<War3ConstructionState>();

    internal War3ConstructionState EnsureState() => Owner?.EcsUnit?.EnsureConstructionState();

    float _duration
    {
        get =>State()?.Duration??World.TickSeconds;
        set { if(State() is { } state)state.Duration=value; }
    }
    float _elapsed
    {
        get =>State()?.Elapsed??0;
        set { if(State() is { } state)state.Elapsed=value; }
    }
    internal float _lifeProgressRatio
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
    internal bool _cancelled
    {
        get =>State()?.Cancelled??false;
        set { if(State() is { } state)state.Cancelled=value; }
    }
    internal bool _workerStored
    {
        get =>State()?.WorkerStored??false;
        set { if(State() is { } state)state.WorkerStored=value; }
    }
    internal bool _workerWasPaused
    {
        get =>State()?.WorkerWasPaused??false;
        set { if(State() is { } state)state.WorkerWasPaused=value; }
    }
    internal bool _workerWasInvulnerable
    {
        get =>State()?.WorkerWasInvulnerable??false;
        set { if(State() is { } state)state.WorkerWasInvulnerable=value; }
    }
    internal bool _workerWasUntargetable
    {
        get =>State()?.WorkerWasUntargetable??false;
        set { if(State() is { } state)state.WorkerWasUntargetable=value; }
    }
    internal bool _workerPathingEnabled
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

    public ConstructionProgress(UnitLegacy structure,float duration,UnitLegacy worker=null,
        ConstructionStyle style=ConstructionStyle.Neutral,
        Action<UnitLegacy,bool> completedOrCancelled=null,float startLifeFraction=.1f)
    {
        Owner=structure;
        War3ConstructionState state=structure?.EcsUnit?.EnsureConstructionState();
        if(state==null)return;
        state.Duration=Math.Max(World.TickSeconds,duration);
        state.Style=style;
        state.StartLifeFraction=Math.Clamp(startLifeFraction,0.01f,1f);
        state.InitialWorker=worker;
        state.Hooks.CompletedOrCancelled=completedOrCancelled;
        if(worker!=null)state.ActiveWorkers.Add(worker);
    }

    public int Percent=>Math.Clamp((int)MathF.Floor(_elapsed/_duration*100f),0,100);
    public bool IsPaused=>!ConstructionSystem.CanAdvance(this);
    public UnitLegacy Worker=>ActiveWorkerList.Count>0?ActiveWorkerList[0]:_initialWorker;
    public int WorkerCount=>ActiveWorkerList.Count;
    public ConstructionStyle Style=>_style;
    // 多农民加速建造的资源扣除回调: (playerId, gold, lumber) -> 是否扣除成功
    // 由游戏层注入; 未注入时不扣除资源 (兼容测试代码)
    public Func<int,int,int,bool> TrySpendResources
    {
        get => State()?.Hooks.TrySpendResources;
        set { if(State() is { } state)state.Hooks.TrySpendResources=value; }
    }
    // 建筑原始成本 (金/木), 用于计算额外农民的 15% 加价
    public int BaseGoldCost
    {
        get => State()?.BaseGoldCost ?? 0;
        set { if(State() is { } state)state.BaseGoldCost=value; }
    }
    public int BaseLumberCost
    {
        get => State()?.BaseLumberCost ?? 0;
        set { if(State() is { } state)state.BaseLumberCost=value; }
    }


    public bool IsFinished=>_finished;
    public bool IsConstructing=>!_finished&&!_cancelled;


    /// <summary>Rescales total and elapsed time together, preserving current progress.</summary>
    public void ScaleDuration(float factor)=>ConstructionSystem.ScaleDuration(this,factor);

    public bool CancelConstruction()=>ConstructionSystem.CancelConstruction(this);

    public bool TryAttachWorker(UnitLegacy worker)=>ConstructionSystem.TryAttachWorker(this,worker);

    public void DetachWorker(UnitLegacy worker)=>ConstructionSystem.DetachWorker(this,worker);
}
