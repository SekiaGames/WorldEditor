using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>AEsf: fixed area with independent AEsd recipient warning/impact timers.</summary>

public sealed class RuntimeStarfallAbility(War3ObjectData objects=null) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal TargetFlags _targets;
    UnitStarfallChannel State()=>Owner?.EcsUnit?.GetComponent<UnitStarfallChannel>();
    UnitStarfallChannel Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitStarfallChannel>()??u.AddComponent<UnitStarfallChannel>();}return s;}
    internal float _remaining{get=>State()?.Remaining??0;set{var s=Ensure();if(s!=null)s.Remaining=value;}}
    internal float _watchdog{get=>State()?.Watchdog??0;set{var s=Ensure();if(s!=null)s.Watchdog=value;}}
    internal int _emptyWaves{get=>State()?.EmptyWaves??0;set{var s=Ensure();if(s!=null)s.EmptyWaves=value;}}
    internal Vec2 _point{get=>State()?.Point??default;set{var s=Ensure();if(s!=null)s.Point=value;}}
    internal EntityRef<War3SpecialEffect> _rain{get=>State()?.Rain??default;set{var s=Ensure();if(s!=null)s.Rain=value;}}
    internal RuntimeMonsoonAbility.Payload _payload{get=>State()?.Payload??default;set{var s=Ensure();if(s!=null)s.Payload=value;}}
    internal Dictionary<UnitLegacy,RuntimeStarfallDrainAbility> _recipients=>Ensure()?.Recipients;
    internal HashSet<UnitLegacy> _seen=>Ensure()?.Seen;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override float ExpectedChannelDuration=>Duration;
    public float Damage { get; private set; }
    public float Interval { get; private set; }
    public float BuildingDamageFactor { get; private set; }
    public float Duration { get; private set; }
    public string RainArt { get; private set; } = "";
    public void RefreshStarfallData()
    {
        int level=Math.Max(1,Level);
        Damage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        Interval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,1));
        BuildingDamageFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,1));
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        _targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_targets==TargetFlags.None)_targets=TargetFlags.Ground|TargetFlags.Air
            |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        string effectId=RuntimeAbilityNumbers.ReadString(ObjectData,"EfctID",level).Split(',')[0].Trim();
        RainArt=objects?.GetBuff(effectId)?.GetString("Effectart","")??"";
    }
    public override void OnLevelUp()=>RefreshStarfallData();
    public override void OnLevelDown()=>RefreshStarfallData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>StarfallAbilitySystem.Begin(this,target,point);
    internal void UpdateRecipients()=>StarfallAbilitySystem.UpdateRecipients(this);
    internal void ClearRecipients()=>StarfallAbilitySystem.ClearRecipients(this);
    internal void ClearRain()=>StarfallAbilitySystem.ClearRain(this);

    protected override void OnCastFinished(bool interrupted,bool successful)
    {_remaining=0;ClearRain();ClearRecipients();}
    public override void OnRemove()
    {if(IsCasting)CancelCast();_remaining=0;ClearRain();ClearRecipients();base.OnRemove();}
}

// CAbilityStarfallDrain and CAbilityMonsoonDrain have identical initializer and
// phase-dispatch entries (57f3e0/587930); their class/rawcode identities differ.

public sealed class RuntimeStarfallDrainAbility : RuntimeMonsoonDrainAbility
{
    internal RuntimeStarfallDrainAbility(RuntimeMonsoonAbility.Payload payload,bool building,float initial)
        :base(payload,building,initial) { }
}
