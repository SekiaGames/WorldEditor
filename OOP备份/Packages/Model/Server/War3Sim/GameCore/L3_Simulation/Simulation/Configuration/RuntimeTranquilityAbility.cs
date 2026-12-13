using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>AEtq: fixed region granting one shared AEtr life-regeneration modifier per recipient.</summary>

public sealed class RuntimeTranquilityAbility(War3ObjectData objects=null) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal TargetFlags _allowedTargets;
    UnitTranquilityChannel State()=>Owner?.EcsUnit?.GetComponent<UnitTranquilityChannel>();
    UnitTranquilityChannel Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitTranquilityChannel>()??u.AddComponent<UnitTranquilityChannel>();}return s;}
    internal float _remaining{get=>State()?.Remaining??0;set{var s=Ensure();if(s!=null)s.Remaining=value;}}
    internal float _area{get=>State()?.Area??0;set{var s=Ensure();if(s!=null)s.Area=value;}}
    internal float _rate{get=>State()?.Rate??0;set{var s=Ensure();if(s!=null)s.Rate=value;}}
    internal Vec2 _point{get=>State()?.Point??default;set{var s=Ensure();if(s!=null)s.Point=value;}}
    internal EntityRef<War3SpecialEffect> _areaArt{get=>State()?.AreaArt??default;set{var s=Ensure();if(s!=null)s.AreaArt=value;}}
    internal TargetFlags _castTargets{get=>State()?.CastTargets??TargetFlags.None;set{var s=Ensure();if(s!=null)s.CastTargets=value;}}
    internal string RegenRawcode{get=>State()?.RegenRawcode??"";set{var s=Ensure();if(s!=null)s.RegenRawcode=value;}}
    internal Dictionary<UnitLegacy,RuntimeTranquilityRegenAbility> _recipients=>Ensure()?.Recipients;
    internal HashSet<UnitLegacy> _seen=>Ensure()?.Seen;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override float ExpectedChannelDuration=>Duration;
    public float HealingPerInterval { get; private set; }
    public float Interval { get; private set; }
    public float Duration { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;
    public void RefreshTranquilityData()
    {
        int level=Math.Max(1,Level);
        HealingPerInterval=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        Interval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,1));
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Shapes)==0)_allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        if((_allowedTargets&TargetRules.Relations)==0)_allowedTargets|=TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self;
        _allowedTargets|=TargetFlags.Alive;
    }
    public override void OnLevelUp()=>RefreshTranquilityData();
    public override void OnLevelDown()=>RefreshTranquilityData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>TranquilityAbilitySystem.Begin(this,target,point);
    internal void UpdateRecipients()=>TranquilityAbilitySystem.UpdateRecipients(this);
    internal void ClearRecipients()=>TranquilityAbilitySystem.ClearRecipients(this);

    protected override void OnCastFinished(bool interrupted,bool successful)
    {_remaining=0;ClearRecipients();}
    public override void OnRemove()
    {if(IsCasting)CancelCast();_remaining=0;ClearRecipients();base.OnRemove();}
}

/// <summary>CAbilityTranquilityRegen: native 525470 installs a life-regeneration property modifier.</summary>

public sealed class RuntimeTranquilityRegenAbility : Ability

{
    readonly float _rate;
    public RuntimeTranquilityRegenAbility(float rate=0) { _rate = rate; _isPassiveOverride = true; }
    internal float RateValue => _rate;
    public override string Name=>ObjectData?.GetString("Name","Tranquility Regen")??"Tranquility Regen";
    internal void AddSource(Ability source)=>TranquilityRegenSystem.AddSource(this,source);
    internal void RemoveSource(Ability source)=>TranquilityRegenSystem.RemoveSource(this,source);
    public override void OnAdd()=>RefreshRegeneration();
    internal void RefreshRegeneration()=>TranquilityRegenSystem.Refresh(this);
    public override void OnRemove()
    {TranquilityRegenSystem.Clear(this);base.OnRemove();}
    public override void OnDeath(){Owner.RemoveAbility(this);base.OnDeath();}
}
