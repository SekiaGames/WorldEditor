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
    public float FullDamage => Math.Max(0, GetLevelFloat("DataA", 0, 0f));
    public float FullDamageInterval => Math.Max(World.TickSeconds, GetLevelFloat("DataB", 0, 1f));
    public float HalfDamage => Math.Max(0, GetLevelFloat("DataC", 0, 0f));
    public float HalfDamageInterval => Math.Max(World.TickSeconds, GetLevelFloat("DataD", 0, 1f));
    public float BuildingDamageFactor => Math.Max(0, GetLevelFloat("DataE", 0, 1f));
    public float MaximumDamagePerWave => Math.Max(0, GetLevelFloat("DataF", 0, 0f));
    public float TotalDuration => Math.Max(0, GetLevelFloat("Dur", 0, 0f));
    public War3ObjectData Objects=>objects;
    public float FullDamageDuration => Math.Clamp(GetLevelFloat("HeroDur", 0, TotalDuration), 0, TotalDuration);
    public TargetFlags AllowedTargets=>_allowedTargets;
    public string EmberArt=>_emberArt;

    public void RefreshFlameStrikeData()
    {
        int level=Math.Max(1,Level);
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
