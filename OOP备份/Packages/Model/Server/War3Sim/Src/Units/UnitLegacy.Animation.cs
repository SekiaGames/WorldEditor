using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class UnitLegacy
{
    EntityRef<UnitAnimationData> _animationDataBound;
    UnitAnimationState _animationFallback = new();

    internal ref UnitAnimationState _animation
    {
        get
        {
            if (_animationDataBound.Entity is { } data) return ref data.State;
            return ref _animationFallback;
        }
    }

    internal void BindAnimation(UnitAnimationData data)
    {
        _animationDataBound = data;
        data.State = _animationFallback;
    }
    // Intrinsic movement exists before the lazy Amov executor is allocated.
    bool HasMovementAnimationComponent => this.HasCapability(UnitCapabilities.Movement) || Abilities.Move != null;

    // JASS presentation commands are consumed by the render peer.
    public string AnimationRequest { get => _animation.Request; set { _animation.Request = value; War3UnitBridge.SyncAnimationView(this); } }
    public int AnimationIndexRequest { get => _animation.IndexRequest; set => _animation.IndexRequest = value; }
    // D-ANI-04: SetUnitAnimationWithRarity 第3参 raritycontrol。
    // 取证(1.27 Game.dll): native 0x6F1F73C0 把 rarity 减 1 后二值化 ——
    //   rarity==0(RARITY_FREQUENT) -> flags 0x10
    //   rarity==1(RARITY_RARE)     -> flags 0x20
    // 该 flags 作为第4参传入内部函数 0x6F1F7280, 再传到 0x6F186590, 于
    // 0x6F1866CC 被 `and edx,0x10` 掩码后于 0x6F1A2300 消费: flags&0x10
    // 非0 时走"取最大值"分支, 为0 时以常量 0x6F950D8C(=1.0f) 为初值比较。
    // 对照普通 SetUnitAnimation(0x6F1F7230) 传的是 `push 0`, 即完全关闭该筛选。
    // 语义: rarity 决定同一标签下多序列变体的挑选开关, 即"是否允许高稀有度变体"。
    // -1 表示本次请求未指定 rarity(普通 SetUnitAnimation / 自动动画), 沿用表现层默认。
    public int AnimationRarity { get => _animation.Rarity; set => _animation.Rarity = value; }
    public Queue<string> AnimationQueue => _animation.Queue;
    public int QueuedAnimationCount => _animation.QueuedCount;
    public int AnimationRequestVersion { get => _animation.RequestVersion; set => _animation.RequestVersion = value; }
    // New orders interrupt cinematic animation; finishing a Stop order does not.
    public int AnimationBehaviorVersion { get => _animation.BehaviorVersion; set => _animation.BehaviorVersion = value; }
    public int AnimationRequestBehaviorVersion { get => _animation.RequestBehaviorVersion; set => _animation.RequestBehaviorVersion = value; }
    public bool AnimationRequestWhileAlive { get => _animation.RequestWhileAlive; set => _animation.RequestWhileAlive = value; }

    public long AnimationCommandVersion => _animation.CommandVersion;
    public long ScriptAnimationCommandVersion => _animation.ScriptCommandVersion;
    public long AttackAnimationCommandVersion => _animation.AttackCommandVersion;
    public long CastAnimationCommandVersion => _animation.CastCommandVersion;
    public float AnimationTimeScale
    {
        get => _animation.TimeScale;
        set => _animation.SetTimeScale(value, HasMovementAnimationComponent);
    }
    public float AnimationClockRate => _animation.ClockRate;
    public bool UsesMovementAnimationClock => _animation.UsesMovementClock(HasMovementAnimationComponent);
    public int AttackAnimationBehaviorVersion => _animation.AttackBehaviorVersion;
    public bool AttackAnimationRequested => _animation.AttackRequested;
    public CastOrder CastAnimationRequest => _animation.CastRequest;
    public int CastAnimationBehaviorVersion => _animation.CastBehaviorVersion;
}
