using System;
namespace ET.OpenWC3;



public abstract class Buff : Ability
{
    internal void ApplyOnRemove()=>BuffLifecycleSystem.ApplyOnRemove(this);

    internal void ApplyOnAdd()=>BuffLifecycleSystem.ApplyOnAdd(this);

    protected Buff() { _intrinsicMorphPersistence = true; }

    protected bool _positive { get => BuffState.Positive; set => BuffState.Positive = value; }
    public bool Positive => _positive;
    protected bool _magic { get => BuffState.Magic; set => BuffState.Magic = value; }
    public bool Magic => _magic;
    protected bool _physical { get => BuffState.Physical; set => BuffState.Physical = value; }
    public bool Physical => _physical;
    public bool TimedLife { get => BuffState.TimedLife; protected set => BuffState.TimedLife = value; }
    public bool Aura { get => BuffState.Aura; protected set => BuffState.Aura = value; }
    public bool ExpirationRunsWhilePaused { get => BuffState.ExpirationRunsWhilePaused; protected set => BuffState.ExpirationRunsWhilePaused = value; }
    protected bool _spellStealable { get => BuffState.SpellStealable; set => BuffState.SpellStealable = value; }
    public bool SpellStealable => _spellStealable;
    public UnitLegacy Caster { get => BuffState.Caster; set => BuffState.Caster = value; }
    public Ability SourceAbility { get => BuffState.SourceAbility; set => BuffState.SourceAbility = value; }
    internal bool SourceContextCaptured { get => BuffState.SourceContextCaptured; set => BuffState.SourceContextCaptured = value; }
    public int SpellStealLevelIndex { get => BuffState.SpellStealLevelIndex; private set => BuffState.SpellStealLevelIndex = value; }
    public int SpellStealSourcePriority { get => BuffState.SpellStealSourcePriority; private set => BuffState.SpellStealSourcePriority = value; }
    public bool DispelSourceRequiresLevel { get => BuffState.DispelSourceRequiresLevel; private set => BuffState.DispelSourceRequiresLevel = value; }
    public float SpellStealRemainingFraction=>BuffLifecycleSystem.SpellStealRemainingFraction(this);
    internal void CaptureSourceContext(int level,Ability source)=>BuffLifecycleSystem.CaptureSourceContext(this,level,source);
    public void CopyInstalledSourceContext(Buff source)=>BuffLifecycleSystem.CopyInstalledSourceContext(this,source);
    public float Duration { get => BuffState.Duration; set => BuffState.Duration = value; }
    public bool Permanent { get => BuffState.Permanent; set => BuffState.Permanent = value; }
    int ExpireTickFallback { get => BuffState.ExpireTickFallback; set => BuffState.ExpireTickFallback = value; }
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
    internal void InvokeBuffAdd()=>OnBuffAdd();
    internal void InvokeBuffRemove()=>OnBuffRemove();

    public void BindBuffObjectData(string rawcode, ET.OpenWC3.Game.War3TypeData data, int level,
        UnitLegacy caster = null, Ability sourceAbility = null)
        =>BuffLifecycleSystem.BindBuffObjectData(this,rawcode,data,level,caster,sourceAbility);

    public float RemainingSeconds=>BuffLifecycleSystem.RemainingSeconds(this);
    public string VisualModelPath=>BuffLifecycleSystem.VisualModelPath(this);
    public string VisualAttachmentPoint=>BuffLifecycleSystem.VisualAttachmentPoint(this);
    public bool VisualAllowedWhileAirborne => BuffState.VisualAllowedWhileAirborne || !Aura;
    protected string _visualModelPath { set => BuffState.VisualModelPath = value; }
    protected string _visualAttachmentPoint { set => BuffState.VisualAttachmentPoint = value; }
    protected bool _visualWhileAirborne { set => BuffState.VisualAllowedWhileAirborne = value; }
    internal float VisualAgeElapsed
    {
        get => BuffState.VisualAgeSeconds;
        set { BuffState.VisualAgeSeconds = value; BuffState.HasVisualAgeSeconds = true; }
    }
    public float VisualAgeSeconds=>BuffLifecycleSystem.VisualAgeSeconds(this);

    public void TickExpiration()=>BuffLifecycleSystem.TickExpiration(this);
}
