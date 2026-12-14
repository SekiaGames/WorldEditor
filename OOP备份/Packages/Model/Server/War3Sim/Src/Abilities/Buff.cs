using System;
namespace ET.OpenWC3;



public abstract class Buff : Ability
{
    internal void ApplyOnRemove()
    {
        OnBuffRemove();
    }

    internal void ApplyOnAdd()
    {
        if(!SourceContextCaptured)CaptureSourceContext(Level,SourceAbility);
                OnBuffAdd();
                // 永久 buff 用 int.MaxValue 作为到期 tick, 语义等价于"永不移除"。
                ExpireTick = Permanent
                    ? int.MaxValue
                    : Owner.World.Tick + (int)(Duration / World.TickSeconds);
                {}
    }

    protected Buff() { _intrinsicMorphPersistence = true; }

    protected bool _positive { get => BuffState.Positive; set => BuffState.Positive = value; }
    public virtual bool Positive => _positive;
    protected bool _magic { get => BuffState.Magic; set => BuffState.Magic = value; }
    public virtual bool Magic => _magic;
    protected bool _physical { get => BuffState.Physical; set => BuffState.Physical = value; }
    public virtual bool Physical => _physical;
    public virtual bool TimedLife { get => BuffState.TimedLife; protected set => BuffState.TimedLife = value; }
    // CBuffProgressBar is independent of timed-life death/dispel semantics.
    public virtual bool ShowsDurationBar => TimedLife;
    public bool Aura { get => BuffState.Aura; protected set => BuffState.Aura = value; }
    public virtual bool AutoDispel => true;
    // Opt in when native expiry events remain active under owner control pause.
    public virtual bool ExpirationRunsWhilePaused { get => BuffState.ExpirationRunsWhilePaused; protected set => BuffState.ExpirationRunsWhilePaused = value; }
    // CBuff's +334 transfer permission is separate from magic/dispel traits.
    protected bool _spellStealable { get => BuffState.SpellStealable; set => BuffState.SpellStealable = value; }
    public virtual bool SpellStealable => _spellStealable;
    public UnitLegacy Caster { get; set; }
    public Ability SourceAbility { get; set; }
    bool SourceContextCaptured { get => BuffState.SourceContextCaptured; set => BuffState.SourceContextCaptured = value; }
    public int SpellStealLevelIndex { get => BuffState.SpellStealLevelIndex; private set => BuffState.SpellStealLevelIndex = value; }
    public int SpellStealSourcePriority { get => BuffState.SpellStealSourcePriority; private set => BuffState.SpellStealSourcePriority = value; }
    public bool DispelSourceRequiresLevel { get => BuffState.DispelSourceRequiresLevel; private set => BuffState.DispelSourceRequiresLevel = value; }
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
        SourceContextCaptured=true;
    }
    // Some native transfers rebuild a Buff while retaining its originating
    // ability identity. Copy installed descriptor values without rereading it.
    public void CopyInstalledSourceContext(Buff source)
        =>CaptureSourceContext(Level,source);
    public float Duration { get => BuffState.Duration; set => BuffState.Duration = value; }
    public bool Permanent { get => BuffState.Permanent; set => BuffState.Permanent = value; }
    int ExpireTickFallback { get; set; }   // 绝对到期 tick (确定性, 无累积误差)
    internal void StashExpireTick(int value) => ExpireTickFallback = value;
    internal int ExpireTick
    {
        get => Member.Entity is { } m ? m.ExpireTick : ExpireTickFallback;
        set { if (Member.Entity is { } m) m.ExpireTick = value; else ExpireTickFallback = value; }
    }
    protected void RefreshExpiration(bool roundUp=false)=>BuffLifecycleSystem.RefreshExpiration(this,roundUp);


    public void ApplyDuration(float normalDuration, float heroDuration)=>BuffLifecycleSystem.ApplyDuration(this,normalDuration,heroDuration);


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

    public float RemainingSeconds => MathF.Max(0, ExpireTick - Owner.World.Tick) * World.TickSeconds;
    IRuntimeObjectData _visualDataSource;
    int VisualDataLevel { get; set; }
    BuffVisualDataCache.VisualData _visualData;
    public virtual string VisualModelPath => GetVisualData().ModelPath;
    public virtual string VisualAttachmentPoint => GetVisualData().AttachmentPoint;
    public virtual bool VisualAllowedWhileAirborne=>!Aura;
    int VisualStartTick { get; set; } = int.MinValue;
    public virtual float VisualAgeSeconds
    {
        get
        {
            World ownerWorld = Owner?.World;
            if (ownerWorld == null) return 0f;
            if (VisualStartTick == int.MinValue)
            {
                VisualStartTick = ownerWorld.Tick;
                return 0f;
            }
            return MathF.Max(0, (ownerWorld.Tick - VisualStartTick) * World.TickSeconds);
        }
    }

    BuffVisualDataCache.VisualData GetVisualData()
    {
        int level = Math.Max(1, Level);
        if (!ReferenceEquals(_visualDataSource, ObjectData) || VisualDataLevel != level)
        {
            _visualData = BuffVisualDataCache.Get(ObjectData, level);
            _visualDataSource = ObjectData;
            VisualDataLevel = level;
        }
        return _visualData;
    }



    public void TickExpiration()=>BuffLifecycleSystem.TickExpiration(this);


    public override void OnDeath() => Owner.RemoveAbility(this);
    public override bool CheckCanUse(UnitLegacy target, Vec2 point) => false;   // Buff 非主动
}
