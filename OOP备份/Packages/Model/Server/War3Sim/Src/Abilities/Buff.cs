using System;
namespace ET.OpenWC3;

// 时限 Buff 基类 (对标 CBuffTimed): 绝对到期 tick + onBuffAdd/onBuffRemove 模板
// 属性型 Buff 在 OnBuffAdd 增量施加、OnBuffRemove 精确反向 (对标 CBuffSlow, getter 保持 O(1))


public abstract class Buff : Ability
{
    protected Buff() { _intrinsicMorphPersistence = true; }

    protected bool _positive = true;
    public virtual bool Positive => _positive;
    protected bool _magic = true;
    public virtual bool Magic => _magic;
    protected bool _physical;
    public virtual bool Physical => _physical;
    bool _timedLife;
    public virtual bool TimedLife { get => _timedLife; protected set => _timedLife = value; }
    // CBuffProgressBar is independent of timed-life death/dispel semantics.
    public virtual bool ShowsDurationBar => TimedLife;
    public bool Aura { get; protected set; }
    public virtual bool AutoDispel => true;
    // Opt in when native expiry events remain active under owner control pause.
    bool _expirationRunsWhilePaused;
    public virtual bool ExpirationRunsWhilePaused { get => _expirationRunsWhilePaused; protected set => _expirationRunsWhilePaused = value; }
    // CBuff's +334 transfer permission is separate from magic/dispel traits.
    protected bool _spellStealable = true;
    public virtual bool SpellStealable => _spellStealable;
    public UnitLegacy Caster { get; set; }
    public Ability SourceAbility { get; set; }
    bool _sourceContextCaptured;
    public int SpellStealLevelIndex { get; private set; }
    public int SpellStealSourcePriority { get; private set; }
    public bool DispelSourceRequiresLevel { get; private set; }
    public float SpellStealRemainingFraction=>Permanent||Duration<=0?1f:
        ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(RemainingSeconds,Duration);
    void CaptureSourceContext(int level,Ability source)
    {
        // 3cdc00 snapshots the source descriptor; 515320 installs +b0/+b4.
        SpellStealLevelIndex=source is Buff b?b.SpellStealLevelIndex:Math.Max(0,level-1);
        SpellStealSourcePriority=source is Buff old?old.SpellStealSourcePriority:
            source?.ObjectData?.GetInt("priority",0,0,0)??0;
        // Descriptor +14 -> Buff bit20000000, copied when source is a Buff.
        DispelSourceRequiresLevel=source is Buff original?original.DispelSourceRequiresLevel:
            source?.HasDispelSourceLevel??false;
        _sourceContextCaptured=true;
    }
    // Some native transfers rebuild a Buff while retaining its originating
    // ability identity. Copy installed descriptor values without rereading it.
    public void CopyInstalledSourceContext(Buff source)
        =>CaptureSourceContext(Level,source);
    public float Duration;
    /// <summary>
    /// 永久 buff：物编 Dur/HeroDur=0 在原版表示"永不失效"而非"零秒"。
    ///
    /// 原版 1.27 里 Doom(ANdo) 的 Dur=0/HeroDur=0 就是永久沉默+DoT(直到目标死亡)，
    /// D-01 差异的根因就是这里按 0 算到期 tick 导致"下一拍自删"，沉默/每秒 DoT/
    /// 死亡召唤末日守卫全部近乎不生效。Game.dll 的判定是"剩余时间<=0 才移除"，
    /// 零值必须走**永久**分支。
    /// </summary>
    public bool Permanent;
    int _expireTick;   // 绝对到期 tick (确定性, 无累积误差)
    protected void RefreshExpiration(bool roundUp=false)
    {
        if(Owner?.World==null)return;
        float ticks=Duration/World.TickSeconds;
        _expireTick=Permanent?int.MaxValue:Owner.World.Tick+(int)(roundUp?MathF.Ceiling(ticks):ticks);
    }

    /// <summary>
    /// 按物编的 Dur/HeroDur 赋值，并把"0 解释为永久"（原版语义，见 <see cref="Permanent"/>）。
    /// 所有需要按等级区分英雄/普通时长的 buff 都应走这里，别再直接写 `buff.Duration=...`。
    /// </summary>
    public void ApplyDuration(float normalDuration, float heroDuration)
    {
        float duration = Owner?.UsesHeroSpellRules == true ? heroDuration : normalDuration;
        if (duration <= 0f)
        {
            Permanent = true;   // Dur=0 -> 永久
            Duration = 0f;
            return;
        }
        Permanent = false;
        Duration = duration;
    }

    protected abstract void OnBuffAdd();
    protected abstract void OnBuffRemove();

    public void BindBuffObjectData(string rawcode, IRuntimeObjectData data, int level,
        UnitLegacy caster = null, Ability sourceAbility = null)
    {
        BindObjectData(rawcode, data, level);
        Caster = caster;
        SourceAbility = sourceAbility;
        CaptureSourceContext(level,sourceAbility);
        Duration = GetLevelFloat("Dur", fallback: GetLevelFloat("adur", fallback: Duration));
    }

    public float RemainingSeconds => MathF.Max(0, _expireTick - Owner.World.Tick) * World.TickSeconds;
    IRuntimeObjectData _visualDataSource;
    int _visualDataLevel;
    BuffVisualDataCache.VisualData _visualData;
    public virtual string VisualModelPath => GetVisualData().ModelPath;
    public virtual string VisualAttachmentPoint => GetVisualData().AttachmentPoint;
    public virtual bool VisualAllowedWhileAirborne=>!Aura;
    // 视觉动画时间轴 = buff 的**实例年龄**, 由"首次观测到的 tick"直接求差。
    //
    // 旧实现是 MathF.Max(0, Duration - RemainingSeconds), 即把剩余时长反推成
    // 已存活时间。短时长 buff 上两者等价, 但时长一大就会精度塌陷:
    //   魔法盾(ANms)物编 Dur/HeroDur 全为 0(原版语义 = 永久), 旧代码为绕开
    //   "Permanent 时 age 恒为 0"而写了 Duration = 1_000_000f。此时
    //   _expireTick 落在 2e7 量级, 该量级 float 的 ULP 已是 2 个 tick(0.1s),
    //   而 1e6 附近的表示精度只剩 0.0625s, 于是时间轴退化为
    //   0 / 0.0625 / 0.125 / 0 / 0 / 0.125 这种不均匀步进(实测, 20 tick/s)。
    //   ManaShieldCaster.mdx 的循环序列只有 1000ms, 时间轴跳 125ms 就等于
    //   该特效只剩约 8 个有效帧位 —— 这就是"娜迦魔法盾动画卡顿"的根因。
    // 用 tick 差只做小整数运算, 精度与时长量级无关; 且 Permanent buff 也能
    // 正常推进(旧实现在 Permanent 时 Duration=0, age 恒为 0, TargetArt 会
    // 冻在第 0 帧)。光环 buff 仍自行累计(见 AuraBuff), 不受影响。
    //
    // 起点取"首次访问到的 tick": 与旧实现"加身瞬间 age=0"的观感一致,
    // 循环动画的相位差异不可观测。getter 不加锁, 只在首次写入一个 int。
    int _visualStartTick = int.MinValue;
    public virtual float VisualAgeSeconds
    {
        get
        {
            World ownerWorld = Owner?.World;
            if (ownerWorld == null) return 0f;
            if (_visualStartTick == int.MinValue)
            {
                _visualStartTick = ownerWorld.Tick;
                return 0f;
            }
            return MathF.Max(0, (ownerWorld.Tick - _visualStartTick) * World.TickSeconds);
        }
    }

    BuffVisualDataCache.VisualData GetVisualData()
    {
        int level = Math.Max(1, Level);
        if (!ReferenceEquals(_visualDataSource, ObjectData) || _visualDataLevel != level)
        {
            _visualData = BuffVisualDataCache.Get(ObjectData, level);
            _visualDataSource = ObjectData;
            _visualDataLevel = level;
        }
        return _visualData;
    }

    public override void OnAdd()
    {
        if(!_sourceContextCaptured)CaptureSourceContext(Level,SourceAbility);
        OnBuffAdd();
        // 永久 buff 用 int.MaxValue 作为到期 tick, 语义等价于"永不移除"。
        _expireTick = Permanent
            ? int.MaxValue
            : Owner.World.Tick + (int)(Duration / World.TickSeconds);
        {}
    }

    public override void OnRemove() => OnBuffRemove();

    public override void OnTick(float dt)
        => TickExpiration();

    public void TickExpiration()
    {
        if (Permanent) return;   // 永久 buff 不走到期判定
        if (Owner.World.Tick >= _expireTick)
        {
            {}
            Owner.RemoveAbility(this);   // 到点自删 (对标 CBuffTimed.onTick → unit.remove)
        }
    }

    /// <summary>
    /// 死亡即移除本 buff（对标原版：单位死亡时其身上所有 buff 一次性清理）。
    /// 100+ 个 Buff 子类依赖"死亡时自删"避免属性修正泄漏(护甲/移速不回退)。
    /// Permanent 只豁免**时间到期**, 不豁免单位死亡 —— Doom 的沉默必须随目标
    /// 死亡解除, 且 OnDeath 的末日守卫召唤必须在死亡瞬间触发。
    /// </summary>
    public override void OnDeath() => Owner.RemoveAbility(this);
    public override bool CheckCanUse(UnitLegacy target, Vec2 point) => false;   // Buff 非主动
}
