﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>ANhs: point-targeted channel, one capped area-healing pulse per wave.</summary>


public sealed class RuntimeHealingSprayAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    Vec2 _center;
    int _nextWaveTick;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>WaveCount*WaveInterval;
    public float HealingPerWave { get; private set; }
    public float WaveInterval { get; private set; }
    public int MissileCount { get; private set; }
    public float MaximumHealingPerWave { get; private set; }
    public float BuildingHealingFactor { get; private set; }
    public int WaveCount { get; private set; }
    public int CompletedWaves { get; private set; }

    public void RefreshHealingSprayData()
    {
        int level=Math.Max(1,Level);
        HealingPerWave=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        WaveInterval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        MissileCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,0));
        MaximumHealingPerWave=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0));
        BuildingHealingFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,1));
        WaveCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataF",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshHealingSprayData();
    public override void OnLevelDown()=>RefreshHealingSprayData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        CompletedWaves=0;
        if(Owner?.World==null||WaveCount<=0)return;
        _center=point;
        _nextWaveTick=Owner.World.Tick+IntervalTicks;
        Owner.Flags|=UnitFlags.Channeling;
        SprayMissiles();
    }
    int IntervalTicks=>Math.Max(1,(int)MathF.Ceiling(WaveInterval/World.TickSeconds));
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(!Owner.Alive||Owner.Stunned||Owner.Silenced||IsDisabled||IsRuntimeLocked)
        {FinishChannel(interrupted:true);return;}
        if(Owner.World.Tick<_nextWaveTick)return;
        HealWave();CompletedWaves++;
        if(CompletedWaves>=WaveCount)FinishChannel(interrupted:false);
        else {_nextWaveTick+=IntervalTicks;SprayMissiles();}
    }
    void HealWave()
    {
        var world=Owner.World;
        using var query=RuntimeSpatialUnitQuery.RentAround(world,_center,ConfiguredAreaOfEffect);
        var targets=query.Units;int count=0;
        for(int i=0;i<targets.Count;i++)
        {
            UnitLegacy unit=targets[i];
            if(unit.Alive&&!unit.Removed&&unit.Life<unit.MaxLife
                &&Vec2.Dist(unit.Pos,_center)<=ConfiguredAreaOfEffect
                &&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true))targets[count++]=unit;
        }
        targets.RemoveRange(count,targets.Count-count);world.SortUnitsBySimulationId(targets);
        if(targets.Count==0)return;
        // 56a910 caps each target at DataD / candidate count BEFORE applying
        // DataE. Reduced building healing is not redistributed to other units.
        float perTarget=MaximumHealingPerWave>0
            ?Math.Min(HealingPerWave,MaximumHealingPerWave/targets.Count):HealingPerWave;
        string buffId=BuffRawcodes.FirstOrDefault();
        string art=string.IsNullOrWhiteSpace(buffId)?"":objects?.GetBuff(buffId)?.GetString("TargetArt","")??"";
        foreach(var unit in targets)
        {
            unit.Heal(perTarget*(unit.IsBuilding?BuildingHealingFactor:1));
            if(!string.IsNullOrWhiteSpace(art)&&art!="_")
                foreach(string model in art.SplitConfig(',',StringSplitOptions.RemoveEmptyEntries))
                    world.AddSpecialEffectTarget(model,unit,lifeSpan:WaveInterval);
        }
    }
    void SprayMissiles()
    {
        if(string.IsNullOrWhiteSpace(MissileArt)||MissileArt=="_")return;
        for(int i=0;i<MissileCount;i++)
        {
            float angle=2*MathF.PI*i/Math.Max(1,MissileCount);
            Vec2 destination=_center+new Vec2(MathF.Cos(angle),MathF.Sin(angle))*ConfiguredAreaOfEffect*.6f;
            Vec2 delta=destination-Owner.Pos;
            War3LineMissileOps.Create(Owner.World, Owner, delta, delta.Length,
                MissileArt, MissileSpeed > 0 ? MissileSpeed : delta.Length / WaveInterval, null);
        }
    }
    public override void OnRemove()
    {if(IsCasting)CancelCast();base.OnRemove();}
}
