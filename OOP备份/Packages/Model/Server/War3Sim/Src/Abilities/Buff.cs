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
                ExpireTick = Permanent ? int.MaxValue : Owner.World.Tick + (int)(Duration / World.TickSeconds);
    }




    protected Buff() { _intrinsicMorphPersistence = true; }

    protected bool _positive { get => BuffState.Positive; set => BuffState.Positive = value; }
    public bool Positive => _positive;
    protected bool _magic { get => BuffState.Magic; set => BuffState.Magic = value; }
    public bool Magic => _magic;
    protected bool _physical { get => BuffState.Physical; set => BuffState.Physical = value; }
    public bool Physical => _physical;
    public bool TimedLife { get => BuffState.TimedLife; protected set => BuffState.TimedLife = value; }
    // CBuffProgressBar is independent of timed-life death/dispel semantics.
    public bool Aura { get => BuffState.Aura; protected set => BuffState.Aura = value; }
    // Opt in when native expiry events remain active under owner control pause.
    public bool ExpirationRunsWhilePaused { get => BuffState.ExpirationRunsWhilePaused; protected set => BuffState.ExpirationRunsWhilePaused = value; }
    // CBuff's +334 transfer permission is separate from magic/dispel traits.
    protected bool _spellStealable { get => BuffState.SpellStealable; set => BuffState.SpellStealable = value; }
    public bool SpellStealable => _spellStealable;
    public UnitLegacy Caster { get => BuffState.Caster; set => BuffState.Caster = value; }
    public Ability SourceAbility { get => BuffState.SourceAbility; set => BuffState.SourceAbility = value; }
    internal bool SourceContextCaptured { get => BuffState.SourceContextCaptured; set => BuffState.SourceContextCaptured = value; }
    public int SpellStealLevelIndex { get => BuffState.SpellStealLevelIndex; private set => BuffState.SpellStealLevelIndex = value; }
    public int SpellStealSourcePriority { get => BuffState.SpellStealSourcePriority; private set => BuffState.SpellStealSourcePriority = value; }
    public bool DispelSourceRequiresLevel { get => BuffState.DispelSourceRequiresLevel; private set => BuffState.DispelSourceRequiresLevel = value; }
    public float SpellStealRemainingFraction=>Permanent||Duration<=0?1f:
        ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(RemainingSeconds,Duration);
    internal void CaptureSourceContext(int level,Ability source)
    {
        // 3cdc00 snapshots the source descriptor; 515320 installs +b0/+b4.
        SpellStealLevelIndex=source is Buff b?b.SpellStealLevelIndex:Math.Max(0,level-1);
        SpellStealSourcePriority=source is Buff old?old.SpellStealSourcePriority:
            source?.ObjectData.GetInt("priority",0,0,0)??0;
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
    int ExpireTickFallback { get => BuffState.ExpireTickFallback; set => BuffState.ExpireTickFallback = value; }   // 绝对到期 tick (确定性, 无累积误差)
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

    public void BindBuffObjectData(string rawcode, ET.OpenWC3.Game.War3TypeData data, int level,
        UnitLegacy caster = null, Ability sourceAbility = null)
    {
        BindObjectData(rawcode, data, level);
        Caster = caster;
        SourceAbility = sourceAbility;
        CaptureSourceContext(level,sourceAbility);
        Duration = GetLevelFloat("Dur", fallback: GetLevelFloat("adur", fallback: Duration));
    }

    public float RemainingSeconds => MathF.Max(0, ExpireTick - Owner.World.Tick) * World.TickSeconds;
    ET.OpenWC3.Game.War3TypeData _visualDataSource { get => BuffState.VisualDataSource; set => BuffState.VisualDataSource = value; }
    int VisualDataLevel { get => BuffState.VisualDataLevel; set => BuffState.VisualDataLevel = value; }
    BuffVisualDataCache.VisualData _visualData { get => BuffState.VisualData; set => BuffState.VisualData = value; }
    public string VisualModelPath => BuffState.VisualModelPath ?? GetVisualData().ModelPath;
    public string VisualAttachmentPoint => BuffState.VisualAttachmentPoint ?? GetVisualData().AttachmentPoint;
    public bool VisualAllowedWhileAirborne => BuffState.VisualAllowedWhileAirborne || !Aura;
    protected string _visualModelPath { set => BuffState.VisualModelPath = value; }
    protected string _visualAttachmentPoint { set => BuffState.VisualAttachmentPoint = value; }
    protected bool _visualWhileAirborne { set => BuffState.VisualAllowedWhileAirborne = value; }
    internal float VisualAgeElapsed
    {
        get => BuffState.VisualAgeSeconds;
        set { BuffState.VisualAgeSeconds = value; BuffState.HasVisualAgeSeconds = true; }
    }
    int VisualStartTick { get => BuffState.VisualStartTick; set => BuffState.VisualStartTick = value; }
    public float VisualAgeSeconds
    {
        get
        {
            if (BuffState.HasVisualAgeSeconds) return BuffState.VisualAgeSeconds;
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
        if (_visualDataSource != ObjectData || VisualDataLevel != level)
        {
            _visualData = BuffVisualDataCache.Get(ObjectData, level);
            _visualDataSource = ObjectData;
            VisualDataLevel = level;
        }
        return _visualData;
    }



    public void TickExpiration()=>BuffLifecycleSystem.TickExpiration(this);

   // Buff 非主动
}
