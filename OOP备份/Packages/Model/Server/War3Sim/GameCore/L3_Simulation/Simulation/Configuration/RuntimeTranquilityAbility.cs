using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>AEtq: fixed region granting one shared AEtr life-regeneration modifier per recipient.</summary>


public sealed class RuntimeTranquilityAbility(War3ObjectData objects=null) : Ability
{
    TargetFlags _allowedTargets,_castTargets;
    float _remaining,_area,_rate;
    Vec2 _point;
    EntityRef<War3SpecialEffect> _areaArt;
    string _regenRawcode;
    readonly Dictionary<UnitLegacy,RuntimeTranquilityRegenAbility> _recipients=new();
    readonly HashSet<UnitLegacy> _seen=new();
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
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        ClearRecipients();_remaining=Duration;_point=Owner.Pos;_area=ConfiguredAreaOfEffect;_castTargets=_allowedTargets;
        _rate=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(HealingPerInterval,Interval);
        _regenRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",Math.Max(1,Level)).Split(',')[0].Trim();
        if(_regenRawcode.Length!=4)_regenRawcode="AEtr";
        Owner.Flags|=UnitFlags.Channeling;
        string art=AreaEffectArts.FirstOrDefault()??@"Abilities\Spells\NightElf\Tranquility\Tranquility.mdx";
        _areaArt=Owner.World?.AddSpecialEffect(art,_point,lifeSpan:Math.Max(1,Duration));
        UpdateRecipients();
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);if(!IsChanneling)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        _remaining-=Math.Max(0,dt);
        if(_remaining<=0){FinishChannel(false);return;}
        UpdateRecipients();
    }
    void UpdateRecipients()
    {
        _seen.Clear();
        using var query=RuntimeSpatialUnitQuery.RentAround(Owner.World,_point,_area);
        foreach(UnitLegacy unit in query.Units)
        {
            if(!unit.Alive||unit.Removed||Vec2.Dist(unit.Pos,_point)>_area
                ||!unit.CanBeTargetedBy(Owner,_castTargets,useHeroSpellRules:true))continue;
            _seen.Add(unit);
            if(_recipients.TryGetValue(unit,out var old)&&unit.Abilities.Contains(old))continue;
            RuntimeTranquilityRegenAbility regen=null;
            IReadOnlyList<Ability> abilities=unit.Abilities.Items;
            for(int index=0;index<abilities.Count;index++)
                if(abilities[index] is RuntimeTranquilityRegenAbility candidate
                    &&candidate.Rawcode==_regenRawcode)
                {regen=candidate;break;}
            if(regen==null)
            {
                regen=new RuntimeTranquilityRegenAbility(_rate);
                regen.BindObjectData(_regenRawcode,objects?.GetAbility(_regenRawcode),Math.Max(1,Level));
                unit.AddAbility(regen);
            }
            regen.AddSource(this);_recipients[unit]=regen;
        }
        foreach(var pair in _recipients.ToArray())if(!_seen.Contains(pair.Key))
        {pair.Value.RemoveSource(this);_recipients.Remove(pair.Key);}
    }
    void ClearRecipients()
    {
        foreach(var regen in _recipients.Values)regen.RemoveSource(this);
        _recipients.Clear();_seen.Clear();if (_areaArt.Entity is { } areaArt) War3SpecialEffectSystem.Destroy(areaArt);_areaArt=default;
    }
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
    readonly HashSet<Ability> _sources=new();
    float _applied;
    public override string Name=>ObjectData?.GetString("Name","Tranquility Regen")??"Tranquility Regen";
    internal void AddSource(Ability source)=>_sources.Add(source);
    internal void RemoveSource(Ability source)
    {if(_sources.Remove(source)&&_sources.Count==0)Owner?.RemoveAbility(this);}
    public override void OnAdd()=>RefreshRegeneration();
    public override void OnTick(float dt){base.OnTick(dt);RefreshRegeneration();}
    void RefreshRegeneration()
    {
        var config=Owner.World.GameplayConfig;
        float amount=Owner.IsIllusion&&!config.IllusionsCanRestoreLife?0:_rate;
        if(Owner.Ethereal)amount=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(amount,config.EtherealHealBonus);
        if(amount==_applied)return;
        Owner.AlwaysLifeRegenBonus+=amount-_applied;_applied=amount;
    }
    public override void OnRemove()
    {Owner.AlwaysLifeRegenBonus-=_applied;_applied=0;_sources.Clear();base.OnRemove();}
    public override void OnDeath(){Owner.RemoveAbility(this);base.OnDeath();}
}
