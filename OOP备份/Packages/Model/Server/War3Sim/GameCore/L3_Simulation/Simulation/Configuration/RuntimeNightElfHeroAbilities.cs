﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityManaBurn（AEmb）：燃烧目标法力，并造成等同于实际燃烧量的伤害。</summary>


public sealed class RuntimeManaBurnAbility : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MaximumManaDrained { get; private set; }
    public float LaunchDelay { get; private set; }
    public float ArrowLifetime { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshManaBurnData()
    {
        int level=Math.Max(1,Level);
        MaximumManaDrained=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        // WE 字段名: DataB=射箭延迟(0.25s), DataC=箭矢生命周期(1s) — 不是伤害比率。
        LaunchDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        ArrowLifetime=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshManaBurnData();
    public override void OnLevelDown()=>RefreshManaBurnData();
    // 原版施放门禁 FUN_6f5ecfe0 只查通用施放条件, 没有"目标有蓝"分支。
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        UnitLegacy source=Owner;
        World castWorld=source.World;
        float maximum=MaximumManaDrained;
        // 620340 creates the beam at setup and independently schedules
        // d01d2 (DataB damage) and d01d3 (DataC retirement).
        SpellLightningVisuals.CreateBeam(castWorld,source,target,LightningEffects,
            lifeSpan:ArrowLifetime,fadeOut:false);
        // CMissileManaBurn uses its event timer, not travel distance or an
        // optional generic MissileArt model, to dispatch the mana debit.
        War3ManaBurnImpact impact=War3ManaBurnImpactOps.Begin(castWorld,source,target,maximum,LaunchDelay);
        if(LaunchDelay<=0){War3ManaBurnImpactOps.Apply(impact);impact.Dispose();}
    }
}

/// <summary>CAbilityForceOfNature（AEfn）：清除目标区域的树，在施法点召唤至多 DataA 个树人。</summary>

public sealed class RuntimeForceOfNatureAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public int MaximumTrees { get; private set; }
    public float SummonedDuration { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";
    public string SummonedBuffRawcode { get; private set; }="BEfn";

    public void RefreshForceOfNatureData()
    {
        int level=Math.Max(1,Level);
        MaximumTrees=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        SummonedDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,RuntimeAbilityNumbers.ReadFloat(
                ObjectData,"HeroDur",level,0)));
        string rawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",level);
        SummonedUnitRawcode=string.IsNullOrWhiteSpace(rawcode)||rawcode=="-"
            ?"":rawcode.Length>4?rawcode[..4]:rawcode;
        string buff=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level);
        SummonedBuffRawcode=string.IsNullOrWhiteSpace(buff)||buff=="-"
            ?"BEfn":buff.Length>4?buff[..4]:buff;
    }

    public override void OnLevelUp()=>RefreshForceOfNatureData();
    public override void OnLevelDown()=>RefreshForceOfNatureData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&MaximumTrees>0
        &&SummonedUnitRawcode.Length==4;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null||MaximumTrees<=0)return;
        // Native 5b9a70 enumerates the whole area through 5bd1a0, killing
        // every eligible tree before applying min(tree count, DataA).
        // Its creation call uses the cursor coordinates, not tree positions.
        IReadOnlyList<Vec2> consumed=world.SceneJass?.ConsumeTreesInRange(point,
            Math.Max(0,ConfiguredAreaOfEffect),int.MaxValue)??System.Array.Empty<Vec2>();
        for(int i=0;i<Math.Min(consumed.Count,MaximumTrees);i++)
            RuntimeAbilityFactory.SpawnSummoned(objects,Owner,SummonedUnitRawcode,
                point,SummonedDuration,SummonedBuffRawcode,resolveCreationPlacement:true);
    }
}
