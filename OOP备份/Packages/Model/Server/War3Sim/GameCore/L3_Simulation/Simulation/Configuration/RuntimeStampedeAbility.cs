﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityStampede（ANst/Arsp）：DataA 是每秒生成量，持续到 Dur 结束。
/// 五条不重复横向带的移动野兽，碰撞后按 DataE 延迟在 DataD 范围爆炸。
/// </summary>


public sealed class RuntimeStampedeAbility : Ability
{
    double _remaining;
    double _spawnTimer;
    float _emissionInterval;
    int _spawned;

    float _direction;
    int _usedLanes;
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>Duration;
    public int MissileCount { get; private set; }
    public float BeastsPerSecond { get; private set; }
    public float MissileCollisionRadius { get; private set; }
    public float DamagePerMissile { get; private set; }
    public float CollisionRadius { get; private set; }
    public float DamageInterval { get; private set; }
    public float Duration { get; private set; }

    public void RefreshStampedeData()
    {
        int level=Math.Max(1,Level);
        BeastsPerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MissileCount=(int)BeastsPerSecond;
        MissileCollisionRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        DamagePerMissile=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        CollisionRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        DamageInterval=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Enemy
                |TargetFlags.Alive|TargetFlags.Vulnerable;
        else
        {
            if((_allowedTargets&TargetRules.Relations)==0)
                _allowedTargets|=TargetFlags.Enemy;
            if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
                _allowedTargets|=TargetFlags.Alive;
            if((_allowedTargets&(TargetFlags.Vulnerable
                    |TargetFlags.Invulnerable))==0)
                _allowedTargets|=TargetFlags.Vulnerable;
        }
    }
    public override void OnLevelUp()=>RefreshStampedeData();
    public override void OnLevelDown()=>RefreshStampedeData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {

        Vec2 direction=point-Owner.Pos;
        _direction=direction.LengthSquared>.000001f?MathF.Atan2(direction.Y,direction.X):Owner.Facing;
        _usedLanes=0;
        _remaining=Duration;
        // 4ef3a7: immediate emission, then repeating 1/DataA timer (3f7410
        // -> 053ff0 -> 043700). DataE belongs to impact, not emission timing.
        _emissionInterval=BeastsPerSecond>0?1f/BeastsPerSecond:float.PositiveInfinity;
        _spawned=0;
        _spawnTimer=0;
        Owner.Flags|=UnitFlags.Channeling;
        if(_remaining>0&&BeastsPerSecond>0)
        {
            SpawnMissile();_spawned++;
            _spawnTimer=_emissionInterval;
        }
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(!Owner.Alive||Owner.Stunned||Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        double activeTime=Math.Min(Math.Max(0,dt),_remaining);
        _spawnTimer-=activeTime;
        // A frame can cover several native timer firings. Exclude the endpoint
        // at Dur so an expiry frame never emits outside the channel window.
        while(_spawnTimer<=.000001f&&BeastsPerSecond>0
            &&_remaining-activeTime-_spawnTimer>.000001)
        {
            SpawnMissile();
            _spawned++;
            _spawnTimer+=_emissionInterval;
        }
        _remaining=Math.Max(0,_remaining-activeTime);
        if(_remaining<=.000001)FinishChannel(false);
    }
    void SpawnMissile()
    {
        World world=Owner?.World;
        if(world==null)return;
        int lane=2;
        if(_spawned>0)
        {
            int available=5-System.Numerics.BitOperations.PopCount((uint)_usedLanes);
            if(available==0){_usedLanes=0;available=5;}
            int selected=world.ScriptRandom.Stream(39).NextDie(available);
            for(lane=0;lane<5;lane++)if((_usedLanes&(1<<lane))==0&&selected--==0)break;
        }
        _usedLanes|=1<<lane;
        var path=RuntimeStampedePath.Create(Owner.Pos,_direction,ConfiguredAreaOfEffect,lane,world.ScriptRandom.Stream(39).NextUnit());
        ET.OpenWC3.War3StampedeMissileOps.Create(world,Owner,path.Start,path.End,MissileArt,
            MissileSpeed,MissileCollisionRadius,CollisionRadius,DamagePerMissile,DamageInterval,
            _allowedTargets,SpecialArts.ToArray());
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        _remaining=0;
        _spawnTimer=0;
    }
    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        base.OnRemove();
    }
}
