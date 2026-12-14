using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Cluster Rockets（ANcs）：在 DataE/Dur 窗口内按 DataB 周期结算范围波次。</summary>


public sealed class RuntimeClusterRocketsAbility(War3ObjectData objects) : Ability
{
    internal EntityRef<War3ClusterRockets> _activeEffect;
    internal EntityRef<War3SpecialEffect> _areaArt;
    public War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>EffectDuration;
    protected override float ObjectDataArtLifeSpan=>EffectDuration>0
        ?EffectDuration:base.ObjectDataArtLifeSpan;
    public float DamagePerWave=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float DamageInterval=>Math.Max(World.TickSeconds,GetLevelFloat("DataB",0,0));
    public int MissileCount=>Math.Max(0,GetLevelInt("DataC",0,0));
    public float MaximumDamagePerWave=>Math.Max(0,GetLevelFloat("DataD",0,0));
    public float NormalStunDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroStunDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalStunDuration));
    public float EffectDuration { get {
        float duration=Math.Max(0,GetLevelFloat("DataE",0,NormalStunDuration));
        return duration<=0?NormalStunDuration:duration; } }
    public float BuildingDamageFactor=>Math.Max(0,GetLevelFloat("DataF",0,1));
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ClusterRocketsAbilitySystem.OnEffect(this,target,point);


    internal void EffectCompleted(War3ClusterRockets effect)
    {
        if(_activeEffect.Entity!=effect)return;
        if(IsCasting)FinishChannel(interrupted:false);
        else ClearActiveEffect();
    }
    internal void ClearActiveEffect()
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
