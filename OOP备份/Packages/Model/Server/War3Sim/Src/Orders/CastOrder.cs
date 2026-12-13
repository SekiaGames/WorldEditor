using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;

// 施法: 解析到具体技能并施放


public sealed class CastOrder : COrder
{
    public Ability Ability;
    public bool Automatic;
    struct CastState
    {
        public UnitLegacy Target;
        public bool CheckedBeforeQueue;
    }
    CastState _castState;
    public UnitLegacy Target
    {
        get=>_castState.Target;
        set {if(ReferenceEquals(_castState.Target,value))return;_castState.Target=value;NotifyTargetChanged();}
    }
    public object DestructableTarget;
    public Vec2 Point;
    internal bool _castStarted;
    internal bool _effectCommitted;
    internal bool _waitingForCastReady;
    internal float _castPointDuration;
    internal float _castPointRemaining;
    internal float _backswingRemaining;
    internal bool _becameChanneling;
    public bool AnimationPlaybackRequested { get; internal set; }
    internal readonly MovementExecution _approach = new(default);
    internal bool _approachStarted;

    // 诊断与上层行为只在施法者确实正通过寻路接近目标时统计“应当移动”。
    public bool IsInCastPoint => _castStarted && !_waitingForCastReady && !_effectCommitted;
    public float CastPointDuration => _castPointDuration;
    public float CastPointRemaining => _castPointRemaining;
    public bool IsInBackswing => _effectCommitted && Ability?.IsChanneling != true
        && _backswingRemaining > 0f;
    public string CastAnimationPrimaryTag => Ability?.CastAnimationPrimaryTag ?? "Spell";
    public IReadOnlyList<string> CastAnimationSecondaryTags
        => Ability?.CastAnimationSecondaryTags ?? Array.Empty<string>();
    public int CastAnimationPhase => Ability?.IsChanneling == true ? 2
        : IsInBackswing && _becameChanneling ? 3 : 1;

    /// <summary>
    /// 施法是否已经**起手**(2026-10-22): 前摇计时中 / 等待 ICastOrderTiming 就绪 /
    /// 引导中 / 后摇中都算 true; 还在接近目标或尚未进 Execute 则是 false。
    /// 用途: 让 OrderQueue 把"同一技能在施法过程中被重复下令"整条吞掉。
    /// ★ 与 <see cref="IsInCastPoint"/> 的区别: 后者在 _waitingForCastReady 期间是 false,
    ///   而那段等待同样不该被重复点击重启。
    /// </summary>
    public bool HasCastBegun => _castStarted;

    /// <summary>
    /// 两条施法订单是否指向同一次施法(同技能实例、同目标、同点)。
    /// ★ 无目标技能(雷霆一击这类点了就放的)Target/DestructableTarget 恒 null、
    ///   Point 恒等, 天然命中 —— 正是要治的连点卡前摇那一类。
    /// ★ 不比 JassOrderId: 入队前 <see cref="PrepareForQueue"/> 会把它 resolve 成
    ///   技能自己的施法 id, 新旧两条可能一个已 resolve 一个还没, 比了会漏。
    /// </summary>
    internal bool IsSameCastAs(CastOrder other) => other != null
        && ReferenceEquals(Ability, other.Ability)
        && ReferenceEquals(Target, other.Target)
        && ReferenceEquals(DestructableTarget, other.DestructableTarget)
        && Point.X == other.Point.X && Point.Y == other.Point.Y;

    // 切换类技能在修改订单链前先做队列检查，返回 false 的不进入队列。

    internal bool PrepareForQueue()
    {
        if (_castState.CheckedBeforeQueue) return true;
        if (Ability != null) JassOrderId = Ability.ResolveCastOrderId(JassOrderId);
        bool accepted = Ability != null && !Ability.IsDisabled
            && !Ability.Owner.IsIllusion
            && Ability.CheckCastOrder(JassOrderId)
            && Ability.CheckBeforeQueue(Target, Point, JassOrderId);
        _castState.CheckedBeforeQueue = accepted;
        return accepted;
    }

    internal COrder BeginTimedCast()
    {
        if(!Ability.CheckCanUse(Target,Point,JassOrderId))
        {
            Ability.CancelCast();
            return null;
        }
        var provider=Ability;
        if(!provider.IsCastReady(Target))return this;
        var timing=provider.PrepareCastTiming(Target);
        _waitingForCastReady=false;
        _castPointDuration=_castPointRemaining=MathF.Max(0f,timing.Point);
        _backswingRemaining=MathF.Max(0f,timing.Recovery);
        RequestAnimation(Ability.Owner);
        if(!Ability.BeginCastPhase()){AnimationPlaybackRequested=false;return null;}
        if(_castPointRemaining>0)return this;
        _effectCommitted=true;
        if(!CompleteCast())return null;
        return _backswingRemaining>0?this:null;
    }
    internal bool CompleteCast()
    {
        if(Ability.UsesCastOrderTiming&&!Ability.CheckCanUse(Target,Point,JassOrderId))
        {
            Ability.CancelCast();
            return false;
        }
        return Ability.CompleteCast(deferFinish:Ability.UsesCastOrderTiming&&_backswingRemaining>0);
    }
    internal void RequestAnimation(UnitLegacy unit)
    {
        AnimationPlaybackRequested = true;
        unit.BeginCastAnimation(this);
    }

    internal void EndApproach(UnitLegacy u, bool interrupted)
    {
        if (_approachStarted) COrderDispatch.OnEnd(_approach, u, interrupted);
        _approachStarted = false;
    }

    public override string ToString() => $"施放 {Ability.Name}" + (Target != null ? $"→{Target.Name}" : "");
}
