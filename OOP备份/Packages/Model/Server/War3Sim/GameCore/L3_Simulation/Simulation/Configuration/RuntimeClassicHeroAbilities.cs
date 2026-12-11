﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Healing Wave（AOhw）：从首个友军开始，按距离确定性跳跃并逐跳衰减。</summary>


public sealed class RuntimeHealingWaveAbility : Ability
{
    protected override bool SpawnTargetArtsOnCast=>false;
    TargetFlags _targets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float InitialHealing { get; private set; }
    public int TargetCount { get; private set; }
    public float LossFactor { get; private set; }
    public void RefreshHealingWaveData()
    {
        int level=Math.Max(1,Level);
        InitialHealing=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        TargetCount=Math.Max(1,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,1));
        LossFactor=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0),0,1);
        _targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_targets==TargetFlags.None)_targets=TargetFlags.Ground|TargetFlags.Air
            |TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive;
    }
    public override void OnLevelUp()=>RefreshHealingWaveData();
    public override void OnLevelDown()=>RefreshHealingWaveData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>CanHealTarget(Owner,target,_targets);
    internal static bool CanHealTarget(UnitLegacy caster,UnitLegacy target,TargetFlags targets)
    {
        if(target?.Alive!=true||target.Removed||target.Life>=target.MaxLife)return false;
        return target.CanBeTargetedBy(caster,targets,useHeroSpellRules:true);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point)||InitialHealing<=0||TargetCount<=0)return;
        War3HealingWaveOps.Begin(Owner.World,Owner,target,
            InitialHealing,Math.Clamp(1-LossFactor,0,1),ConfiguredAreaOfEffect,
            TargetCount,_targets,MissileArt,MissileSpeed>0?MissileSpeed:1500,
            LightningEffects,TargetArts,TargetAttachments);
    }
}

/// <summary>Death and Decay（AUdd）：引导期间每秒按最大生命百分比伤害区域目标。</summary>


public sealed class RuntimeDeathAndDecayAbility(War3ObjectData objects=null) : Ability
{
    TargetFlags _targets;Vec2 _point;float _remaining,_tickRemaining,_area,_fraction;
    TargetFlags _castTargets;
    EntityRef<War3SpecialEffect> _areaArt;
    string _buffRawcode;
    readonly Dictionary<UnitLegacy,RuntimeDeathDecayBuff> _members=new();
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>Duration;
    public float LifeFractionPerSecond { get; private set; }
    public float DamageInterval { get; private set; }
    public float Duration { get; private set; }
    public void RefreshDeathAndDecayData()
    {
        int level=Math.Max(1,Level);
        LifeFractionPerSecond=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        // 5d2170 rearms BUdd with the constant 1.0; AUdd's effect setup
        // 5b71c0 also passes that constant, without reading DataB.
        DamageInterval=1f;
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        _targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_targets&TargetRules.Shapes)==0)
            _targets|=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Structure;
        _targets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshDeathAndDecayData();
    public override void OnLevelDown()=>RefreshDeathAndDecayData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        _point=point;_remaining=Duration;_tickRemaining=DamageInterval;
        _area=ConfiguredAreaOfEffect;_fraction=LifeFractionPerSecond;_castTargets=_targets;
        _buffRawcode=BuffRawcodes.FirstOrDefault()??"BUdd";
        Owner.Flags|=UnitFlags.Channeling;
        // 5b71c0 creates effect XUdd (FUN_6f5c64b0 returns 0x58556464) and
        // initializes CEffectDeathAndDecay on it. 1.27 UndeadAbilityFunc [XUdd]
        // supplies Effectart=Abilities\Spells\Undead\DeathandDecay\DeathandDecayTarget.mdl;
        // AUdd itself has no AreaEffectArt column, so
        // the old hardcoded DeathAndDecay.mdx fallback never existed in the MPQs.
        string art=AreaEffectArts.FirstOrDefault(candidate=>!string.IsNullOrWhiteSpace(candidate));
        if(string.IsNullOrWhiteSpace(art))
            art=objects?.GetBuff("XUdd")?.GetString("Effectart","")??"";
        if(string.IsNullOrWhiteSpace(art))
            art=@"Abilities\Spells\Undead\DeathandDecay\DeathandDecayTarget.mdl";
        _areaArt=Owner.World?.AddSpecialEffect(art,point,lifeSpan:Math.Max(1f,Duration));
        UpdateMembership();
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);if(!IsChanneling)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        _remaining-=dt;_tickRemaining-=dt;
        if(_remaining<=0){FinishChannel(false);return;}
        UpdateMembership();
        while(_tickRemaining<=0&&_remaining>0)
        {
            Owner.World.Publish(new War3DestroyTreesInRange { Center = _point, Radius = _area });
            _tickRemaining+=DamageInterval;
        }
        if(_remaining<=0)FinishChannel(false);
    }
    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        _remaining=_tickRemaining=0;if (_areaArt.Entity is { } areaArt) War3SpecialEffectSystem.Destroy(areaArt);_areaArt=default;
        foreach(var entry in _members.ToArray())Leave(entry.Key,entry.Value);
        _members.Clear();
    }
    void UpdateMembership()
    {
        UnitLegacy[] eligible=RuntimeSpatialUnitQuery.Around(Owner.World,_point,_area).Where(unit=>unit.Alive&&!unit.Removed
            &&Vec2.Dist(unit.Pos,_point)<=_area&&unit.CanBeTargetedBy(Owner,_castTargets,useHeroSpellRules:true)).ToArray();
        var current=new HashSet<UnitLegacy>(eligible);
        foreach(var entry in _members.ToArray())if(!current.Contains(entry.Key))
        {Leave(entry.Key,entry.Value);_members.Remove(entry.Key);}
        foreach(UnitLegacy unit in eligible)
        {
            if(_members.ContainsKey(unit))continue;
            var buff=unit.Abilities.OfType<RuntimeDeathDecayBuff>().FirstOrDefault(b=>b.Rawcode==_buffRawcode);
            if(buff!=null)buff.AddRegion();
            else
            {
                buff=new RuntimeDeathDecayBuff(_fraction,Owner.World.DeathDecayRng.NextUnit());
                BuffTypeData data=objects?.GetBuff(_buffRawcode);
                if(data!=null)buff.BindBuffObjectData(_buffRawcode,data,Math.Max(1,Level),Owner,this);
                else{buff.BindObjectData(_buffRawcode,ObjectData,Math.Max(1,Level));buff.Caster=Owner;buff.SourceAbility=this;}
                buff.Duration=0;buff.Permanent=true;unit.AddAbility(buff);
            }
            _members[unit]=buff;
        }
    }
    static void Leave(UnitLegacy unit,RuntimeDeathDecayBuff buff)
    {if(unit.Abilities.Contains(buff))buff.RemoveRegion();}
    public override void OnRemove()
    { if(IsCasting)FinishChannel(true);base.OnRemove(); }
}

/// <summary>BUdd: shared per-target timer; overlapping regions retain the first source.</summary>


sealed class RuntimeDeathDecayBuff : Buff
{
    readonly float fraction;
    readonly float initialDelay;
    public RuntimeDeathDecayBuff(float fraction, float initialDelay) { this.fraction = fraction; this.initialDelay = initialDelay; _positive = false; }
    int _nextPulse;int _regions=1;
    public override string Name=>ObjectData?.GetString("Bufftip","Death and Decay")??"Death and Decay";
    public float InitialDelay=>initialDelay;
    public void AddRegion()=>_regions++;
    public void RemoveRegion(){if(--_regions<=0)Owner.RemoveAbility(this);}
    protected override void OnBuffAdd()=>_nextPulse=Owner.World.Tick+Math.Max(1,(int)MathF.Ceiling(initialDelay/World.TickSeconds));
    protected override void OnBuffRemove(){_regions=0;_nextPulse=int.MaxValue;}
    public override void OnTick(float dt)
    {
        if(Owner.World.Tick<_nextPulse)return;
        // 5d2170 stops rearming when its saved source reference no longer resolves.
        // A dead source can still resolve while its unit remains in the world.
        if(Caster==null||Caster.Removed||Caster.World!=Owner.World){_nextPulse=int.MaxValue;return;}
        _nextPulse=Owner.World.Tick+(int)MathF.Ceiling(1f/World.TickSeconds);
        Owner.TakeDamage(new DamageData{Source=Caster,
            Amount=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(Owner.MaxLife,fraction),
            AttackType=AttackType.Spells,DamageType=DamageType.Universal});
    }
}
