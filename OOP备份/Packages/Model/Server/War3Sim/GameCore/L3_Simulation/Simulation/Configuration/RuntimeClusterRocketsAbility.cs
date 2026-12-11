﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Cluster Rockets（ANcs）：在 DataE/Dur 窗口内按 DataB 周期结算范围波次。</summary>


public sealed class RuntimeClusterRocketsAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    EntityRef<War3ClusterRockets> _activeEffect;
    EntityRef<War3SpecialEffect> _areaArt;
    public War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>EffectDuration;
    protected override float ObjectDataArtLifeSpan=>EffectDuration>0
        ?EffectDuration:base.ObjectDataArtLifeSpan;
    public float DamagePerWave { get; private set; }
    public float DamageInterval { get; private set; }
    public int MissileCount { get; private set; }
    public float MaximumDamagePerWave { get; private set; }
    public float EffectDuration { get; private set; }
    public float BuildingDamageFactor { get; private set; }
    public float NormalStunDuration { get; private set; }
    public float HeroStunDuration { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshClusterRocketsData()
    {
        int level=Math.Max(1,Level);
        DamagePerWave=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        // 物编 ANcs/AUfn 实测 DataB=0.25(簇状火箭间隔, 恒定非零),
        // Anc2/Anc3 的 DataB 同为 0.25 -> 中性化行为不变。
        // 上游有Math.Max(World.TickSeconds, ...) 兜底, 0 会被抬到一帧,
        // 不会退化成"每帧都吃一发火箭"的极端情况。
        DamageInterval=Math.Max(World.TickSeconds,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        MissileCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataC",level,0));
        MaximumDamagePerWave=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        NormalStunDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroStunDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalStunDuration));
        EffectDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,NormalStunDuration));
        if(EffectDuration<=0)EffectDuration=NormalStunDuration;
        BuildingDamageFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataF",level,1));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshClusterRocketsData();
    public override void OnLevelDown()=>RefreshClusterRocketsData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||EffectDuration<=0)return;
        ClearActiveEffect();
        // DotA 的 A10M 把持续区域模型放在 MissileArt，原版 ANcs 模板会消费该字段；
        // 通用施法美术只处理 Target/Effect/AreaArt，因此这里显式补出真实物编模型。
        if(!string.IsNullOrWhiteSpace(MissileArt))
            _areaArt=Owner.World.AddSpecialEffect(MissileArt,point,
                lifeSpan:EffectDuration);
        _activeEffect=War3ClusterRocketsOps.Begin(Owner.World,this,point);
        if(IsCasting)Owner.Flags|=UnitFlags.Channeling;
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(IsChanneling&&(!Owner.Alive||Owner.Stunned||Owner.Silenced))
            FinishChannel(interrupted:true);
    }
    internal void EffectCompleted(War3ClusterRockets effect)
    {
        if(_activeEffect.Entity!=effect)return;
        if(IsCasting)FinishChannel(interrupted:false);
        else ClearActiveEffect();
    }
    void ClearActiveEffect()
    {
        if(_activeEffect.Entity!=null)War3ClusterRocketsOps.Cancel(_activeEffect.Entity);
        _activeEffect=default;
        if (_areaArt.Entity is { } areaArt) War3SpecialEffectSystem.Destroy(areaArt);_areaArt=default;
    }
    // Original +388=570ab0 retires the bound CEffectClusterRockets (+9c).
    protected override void OnCastFinished(bool interrupted,bool successful)=>ClearActiveEffect();
    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        ClearActiveEffect();base.OnRemove();
    }
}
