﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>AEsf: fixed area with independent AEsd recipient warning/impact timers.</summary>


public sealed class RuntimeStarfallAbility(War3ObjectData objects=null) : Ability
{
    TargetFlags _targets;
    float _remaining,_watchdog;
    int _emptyWaves;
    Vec2 _point;
    EntityRef<War3SpecialEffect> _rain;
    RuntimeMonsoonAbility.Payload _payload;
    readonly Dictionary<UnitLegacy,RuntimeStarfallDrainAbility> _recipients=new();
    readonly HashSet<UnitLegacy> _seen=new();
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
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        ClearRecipients();ClearRain();_remaining=Duration;_watchdog=1;_emptyWaves=0;_point=Owner.Pos;
        if(Duration>0&&!string.IsNullOrWhiteSpace(RainArt))
        {
            _rain=Owner.World.AddSpecialEffect(RainArt,_point,lifeSpan:Duration);
            if (_rain.Entity is { } rain) rain.PlayStandAfterBirth = true;
        }
        string rawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",Math.Max(1,Level)).Split(',')[0].Trim();
        if(rawcode.Length!=4)rawcode="AEsd";
        var drainData=objects?.GetAbility(rawcode);
        var arts=RuntimeConfigCache.ReadArts(objects?.GetBuff(rawcode)?.GetString("TargetArt","")??"");
        _payload=new RuntimeMonsoonAbility.Payload(Owner,this,rawcode,drainData,
            Damage,Interval,BuildingDamageFactor,ConfiguredAreaOfEffect,_targets,arts,LightningEffects);
        Owner.Flags|=UnitFlags.Channeling;
        UpdateRecipients();
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);if(!IsChanneling)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        _remaining-=Math.Max(0,dt);
        if(_remaining<=0){FinishChannel(false);return;}
        UpdateRecipients();
        _watchdog-=dt;
        while(_watchdog<=.000001f)
        {
            // 5f3490, registered independently at one second by 56ec80.
            _emptyWaves=_seen.Count==0?_emptyWaves+1:0;
            if(_emptyWaves>=3){FinishChannel(true);return;}
            _watchdog+=1;
        }
    }
    void UpdateRecipients()
    {
        var world=Owner.World;_seen.Clear();
        using var query=RuntimeSpatialUnitQuery.RentAround(world,_point,_payload.Radius);
        foreach(var unit in query.Units)
        {
            if(unit.Removed||!unit.Alive||Vec2.Dist(unit.Pos,_point)>_payload.Radius
                ||!unit.CanBeTargetedBy(Owner,_payload.Targets,useHeroSpellRules:true))continue;
            _seen.Add(unit);
            if(_recipients.TryGetValue(unit,out var current)&&unit.Abilities.Items.Contains(current))continue;
            // 5625f0 consumes stream18 before testing for an existing recipient.
            float initial=world.ScriptRandom.Stream(18).NextUnit();
            var drain=unit.Abilities.OfType<RuntimeStarfallDrainAbility>().FirstOrDefault(a=>a.Rawcode==_payload.Rawcode);
            if(drain==null)
            {
                drain=new RuntimeStarfallDrainAbility(_payload,unit.IsBuilding,initial);
                drain.BindObjectData(_payload.Rawcode,_payload.Data??ObjectData,Math.Max(1,Level));
                unit.AddAbility(drain);
            }
            drain.AddSource(this);_recipients[unit]=drain;
        }
        foreach(var pair in _recipients.ToArray())if(!_seen.Contains(pair.Key))
        {pair.Value.RemoveSource(this);_recipients.Remove(pair.Key);}
    }
    void ClearRecipients()
    {
        foreach(var drain in _recipients.Values)drain.RemoveSource(this);
        _recipients.Clear();_seen.Clear();
    }
    void ClearRain()
    {if (_rain.Entity is { } rain) War3SpecialEffectSystem.Destroy(rain);_rain=default;}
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
