﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Flame Strike（AHfs）：高伤阶段、余烬阶段和每波总伤害上限。</summary>


public sealed class RuntimeFlameStrikeAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    string _emberArt="";
    IReadOnlyList<string> _runtimePreloadArts=Array.Empty<string>();
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    // SpecialArt is a list of alternative eruption models, not simultaneous layers.
    protected override bool SpawnSpecialArtsOnCast=>false;
    public override IReadOnlyList<string> RuntimePreloadArts=>_runtimePreloadArts;
    protected override float ObjectDataArtLifeSpan=>TotalDuration>0
        ?TotalDuration:base.ObjectDataArtLifeSpan;
    public float FullDamage { get; private set; }
    public float FullDamageInterval { get; private set; }
    public float HalfDamage { get; private set; }
    public float HalfDamageInterval { get; private set; }
    public float BuildingDamageFactor { get; private set; }
    public float MaximumDamagePerWave { get; private set; }
    public float TotalDuration { get; private set; }
    public War3ObjectData Objects=>objects;
    public float FullDamageDuration { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;
    public string EmberArt=>_emberArt;

    public void RefreshFlameStrikeData()
    {
        int level=Math.Max(1,Level);
        FullDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        FullDamageInterval=Math.Max(World.TickSeconds,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,1));
        HalfDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        HalfDamageInterval=Math.Max(World.TickSeconds,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,1));
        BuildingDamageFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,1));
        MaximumDamagePerWave=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataF",level,0));
        TotalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        FullDamageDuration=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,TotalDuration),0,TotalDuration);
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        string effectId=RuntimeAbilityNumbers.ReadString(ObjectData,"EfctID",level)
            .SplitConfig(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()??"";
        _emberArt=objects?.GetBuff(effectId)?.GetString("EffectArt","")
            .SplitConfig(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()??"";
        _runtimePreloadArts=string.IsNullOrWhiteSpace(_emberArt)?Array.Empty<string>():new[]{_emberArt};
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshFlameStrikeData();
    public override void OnLevelDown()=>RefreshFlameStrikeData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        // 5bc780 submits one initial destructable hit, independently of the
        // periodic unit damage and DataF cap. 001c70 initializes its 500 damage.
        if((_allowedTargets&TargetFlags.Tree)!=0)
            Owner.World.Publish(new War3DamageTreesInRange { Center = point,
                Radius = Math.Max(0,ConfiguredAreaOfEffect), Damage = 500f });
        if(TotalDuration<=0)return;
        if(SpecialArts.Count>0)
            Owner.World.AddSpecialEffect(SpecialArts[Owner.World.Rng.Next(SpecialArts.Count)],
                point,lifeSpan:TotalDuration);
        War3FlameStrikeOps.Begin(Owner.World,this,point);
    }
}
