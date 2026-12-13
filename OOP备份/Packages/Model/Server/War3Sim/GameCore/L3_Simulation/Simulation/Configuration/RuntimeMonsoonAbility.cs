using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>ANmo: area rain (XNmo) and repeated ANmd target bolts while channeling.</summary>


public sealed class RuntimeMonsoonAbility(War3ObjectData objects) : Ability
{
    Vec2 _point;
    internal float _remaining;
    EntityRef<War3SpecialEffect> _rain;
    public int NextReactionTick;
    TargetFlags _targets;
    IReadOnlyList<string> _boltArts=Array.Empty<string>();
    private string DrainRawcode{get;set;}="";
    readonly Dictionary<UnitLegacy,RuntimeMonsoonDrainAbility> _recipients=new();
    readonly HashSet<UnitLegacy> _seen=new();
    UnitLegacy _source;
    AbilityTypeData _data;
    float _damage,_interval,_buildingFactor,_radius;
    IReadOnlyList<string> _lightningEffects=System.Array.Empty<string>();
    internal TargetFlags Targets2=>_targets;
    internal IReadOnlyList<string> BoltArts2=>_boltArts;
    internal IReadOnlyList<string> LightningEffects2=>_lightningEffects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>Duration;
    public float Duration { get; private set; }
    public float Damage { get; private set; }
    public float WaveInterval { get; private set; }
    public float BuildingDamageFactor { get; private set; }
    public string RainArt { get; private set; }="";
    public void RefreshMonsoonData()
    {
        Duration=Math.Max(0,GetLevelFloat("Dur"));
        Damage=Math.Max(0,GetLevelFloat("DataA"));
        WaveInterval=Math.Max(World.TickSeconds,GetLevelFloat("DataB"));
        BuildingDamageFactor=Math.Max(0,GetLevelFloat("DataC"));
        _targets=ConfiguredTargets|TargetFlags.Alive|TargetFlags.Vulnerable;
        string effectId=GetLevelString("EfctID").Split(',')[0].Trim();
        RainArt=objects?.GetBuff(effectId)?.GetString("Effectart","")??"";
        string boltId=GetLevelString("BuffID").Split(',')[0].Trim();
        DrainRawcode=boltId.Length>4?boltId[..4]:boltId;
        var boltData=objects?.GetAbility(boltId);
        _boltArts=RuntimeConfigCache.ReadArts(boltData?.GetString("TargetArt","")??"");
    }
    public override void OnLevelUp()=>RefreshMonsoonData();
    public override void OnLevelDown()=>RefreshMonsoonData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    // 6f5f0fb0 (+100): react to combat, never search the map from idle.
    // 5e5710/5e5850 count non-magic-immune enemies around the attacker;
    // subtract those whose decoded installed motion speed exceeds 1 world unit/s.
    internal void UpdateRecipients()
    {
        World world=Owner.World;
        _seen.Clear();
        using var query=RuntimeSpatialUnitQuery.RentAround(world,_point,_radius);
        foreach(UnitLegacy unit in query.Units)
        {
            if(unit.Removed||!unit.Alive||Vec2.Dist(unit.Pos,_point)>_radius
                ||!unit.CanBeTargetedBy(Owner,_targets,useHeroSpellRules:true))continue;
            _seen.Add(unit);
            if(_recipients.TryGetValue(unit,out var current)&&unit.Abilities.Items.Contains(current))continue;
            // 5624d0 consumes stream28 even when another region already
            // installed this hidden recipient ability.
            float initial=world.ScriptRandom.Stream(28).NextUnit();
            var drain=unit.Abilities.OfType<RuntimeMonsoonDrainAbility>()
                .FirstOrDefault(a=>a.Rawcode==DrainRawcode);
            if(drain==null)
            {
                drain=new RuntimeMonsoonDrainAbility(this,unit.IsBuilding,initial);
                drain.BindObjectData(DrainRawcode,_data??ObjectData,Math.Max(1,Level));
                unit.AddAbility(drain);
            }
            drain.AddSource(this);_recipients[unit]=drain;
        }
        foreach(var pair in _recipients.ToArray())
            if(!_seen.Contains(pair.Key))
            {pair.Value.RemoveSource(this);_recipients.Remove(pair.Key);}
    }
    void ClearRain()
    {
        if (_rain.Entity is { } rain) War3SpecialEffectSystem.Destroy(rain);_rain=default;
        foreach(var drain in _recipients.Values)drain.RemoveSource(this);
        _recipients.Clear();_seen.Clear();
    }
    protected override void OnCastFinished(bool interrupted,bool successful)
    {_remaining=0;ClearRain();}
    public override void OnRemove()
    {if(IsCasting)CancelCast();_remaining=0;ClearRain();base.OnRemove();}
    internal readonly struct Payload
    {
        internal readonly UnitLegacy Source;
        internal readonly Ability Ability;
        internal readonly string Rawcode;
        internal readonly AbilityTypeData Data;
        internal readonly float Damage;
        internal readonly float Interval;
        internal readonly float BuildingFactor;
        internal readonly float Radius;
        internal readonly TargetFlags Targets;
        internal readonly IReadOnlyList<string> BoltArts;
        internal readonly IReadOnlyList<string> LightningEffects;
        internal RuntimeMonsoonAbility Monsoon=>Ability as RuntimeMonsoonAbility;
        internal Payload(UnitLegacy source,Ability ability,string rawcode,AbilityTypeData data,
            float damage,float interval,float buildingFactor,float radius,TargetFlags targets,
            IReadOnlyList<string> boltArts,IReadOnlyList<string> lightningEffects)
        {Source=source;Ability=ability;Rawcode=rawcode;Data=data;Damage=damage;Interval=interval;
         BuildingFactor=buildingFactor;Radius=radius;Targets=targets;BoltArts=boltArts;LightningEffects=lightningEffects;}
    }
}

/// <summary>ANmd: independent initial-delay, warning and impact timers for one recipient.</summary>


public class RuntimeMonsoonDrainAbility : Ability
{
    public RuntimeMonsoonDrainAbility() { _isPassiveOverride = true; }
    readonly RuntimeMonsoonAbility _monsoon;
    readonly UnitLegacy _source;
    readonly float _damage,_initial;
    internal float InitialDelay => _initial;
    internal float DamageValue => _damage;
    internal UnitLegacy DrainSource => _source;
    internal RuntimeMonsoonAbility Monsoon => _monsoon;
    internal bool StillOwned => Owner.Abilities.Items.Contains(this);
    internal RuntimeMonsoonDrainAbility(RuntimeMonsoonAbility.Payload payload,bool building,float initial)
        :this(payload.Monsoon,payload.Source,building,initial,payload.Damage,payload.BuildingFactor) { }
    internal RuntimeMonsoonDrainAbility(RuntimeMonsoonAbility monsoon,bool building,float initial)
        :this(monsoon,monsoon.Owner,building,initial,monsoon.Damage,monsoon.BuildingDamageFactor) { }
    RuntimeMonsoonDrainAbility(RuntimeMonsoonAbility monsoon,UnitLegacy source,bool building,float initial,float damage,float buildingFactor)
    {
        _monsoon=monsoon;_source=source;_initial=initial;
        _damage=building?ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(damage,buildingFactor):damage;
    }
    public override string Name=>ObjectData?.GetString("Name","Monsoon Drain")??"Monsoon Drain";
    internal void AddSource(Ability source)=>MonsoonDrainSystem.AddSource(this,source);
    internal void RemoveSource(Ability source)=>MonsoonDrainSystem.RemoveSource(this,source);
    public override void OnAdd()=>MonsoonDrainSystem.OnAdd(this);
    public override void OnRemove()=>MonsoonDrainSystem.Clear(this);
    public override void OnDeath(){Owner.RemoveAbility(this);base.OnDeath();}
}
