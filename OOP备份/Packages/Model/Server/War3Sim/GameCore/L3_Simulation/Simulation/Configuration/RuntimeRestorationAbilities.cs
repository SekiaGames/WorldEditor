﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>德鲁伊返老还童（Arej）：按物编持续时间周期恢复 DataA 生命与 DataB 法力。</summary>


public sealed class RuntimeRejuvenationAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float TotalLifeRestored { get; private set; }
    public float TotalManaRestored { get; private set; }
    public float RestorationDuration { get; private set; }
    public float HeroRestorationDuration { get; private set; }
    public int FullRestorationFlags { get; private set; }

    public void RefreshRejuvenationData()
    {
        int level=Math.Max(1,Level);
        TotalLifeRestored=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        TotalManaRestored=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        FullRestorationFlags=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,0);
        RestorationDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0);
        HeroRestorationDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,0);
    }

    public override void OnLevelUp()=>RefreshRejuvenationData();
    public override void OnLevelDown()=>RefreshRejuvenationData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true||target.Removed||Owner?.World==null||!CheckConfiguredTarget(target))return false;
        bool life=TotalLifeRestored!=0,mana=TotalManaRestored!=0;
        if(!life&&!mana)return false;
        var config=Owner.World.GameplayConfig;
        // 529400 checks the recipient's illusion flag, then each configured
        // restoration permission, before testing life/mana deficits.
        if(target.IsIllusion&&((life&&config.IllusionsCanRestoreLife!=true)
            ||(mana&&config.IllusionsCanRestoreMana!=true)))return false;
        if(!life&&target.MaxMana==0)return false;
        return (life&&((FullRestorationFlags&1)!=0||target.Life<target.MaxLife))
            ||(mana&&((FullRestorationFlags&2)!=0||target.Mana<target.MaxMana));
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        float duration=target.UsesHeroSpellRules?HeroRestorationDuration:RestorationDuration;
        float lifeRate=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(TotalLifeRestored,duration);
        float manaRate=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(TotalManaRestored,duration);
        string buffRawcode=BuffRawcodes.FirstOrDefault()??"Brej";
        if(War3UnitBridge.FindRejuvenation(target)!=null)
        {
            War3UnitBridge.RefreshRejuvenation(target,buffRawcode,lifeRate,manaRate,duration,Owner);
            return;
        }
        War3UnitBridge.ApplyRejuvenation(target,buffRawcode,lifeRate,manaRate,duration,Owner);
        var display=new AbilityDisplayBuff(true);
        BuffTypeData data=objects?.GetBuff(buffRawcode);
        if(data!=null)display.BindBuffObjectData(buffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else display.BindObjectData(buffRawcode,ObjectData,Math.Max(1,Level));
        display.Permanent=duration<=0;
        target.AddAbility(display);
    }
}





/// <summary>月亮井补给（Ambt）：消耗月亮井法力，为附近友军恢复生命和魔法。</summary>


public sealed class RuntimeMoonWellReplenishAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float TargetManaPerWellMana { get; private set; }
    public float LifePerWellMana { get; private set; }
    public float MinimumWellMana { get; private set; }
    public float AutoCastRange { get; private set; }

    public void RefreshMoonWellData()
    {
        int level=Math.Max(1,Level);
        // AbilityMetaData.slk: Mbt1=Mana Gained, Mbt2=Hit Points Gained.
        TargetManaPerWellMana=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        LifePerWellMana=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        MinimumWellMana=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        AutoCastRange=Math.Max(0,ConfiguredAreaOfEffect);
    }

    public override void OnLevelUp()=>RefreshMoonWellData();
    public override void OnLevelDown()=>RefreshMoonWellData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        // The authored friend mask consumes live directional player alliances.
        // A second Team comparison both rejects new allies and admits no extra valid target.
        =>target?.Alive==true&&!target.Removed
            &&target!=Owner&&Vec2.Dist(Owner.Pos,target.Pos)<=AutoCastRange
            &&(target.Life<target.MaxLife-.01f||target.Mana<target.MaxMana-.01f)
            &&Owner.Mana>=MinimumWellMana&&CheckConfiguredTarget(target);

    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||Owner.Mana<MinimumWellMana||IsDisabled)return false;
        float nearestDistance=float.MaxValue;
        List<UnitLegacy> candidates=Owner.World.RentUnitList();
        Owner.World.CollectNearbyUnits(Owner.Pos,AutoCastRange,candidates);
        for(int i=0;i<candidates.Count;i++)
        {
            UnitLegacy candidate=candidates[i];
            if(!CheckTarget(candidate,candidate.Pos))continue;
            float distance=Vec2.Dist(Owner.Pos,candidate.Pos);
            if(target!=null&&(distance>nearestDistance||distance==nearestDistance
                &&candidate.SimulationId>=target.SimulationId))continue;
            target=candidate;
            nearestDistance=distance;
        }
        Owner.World.ReturnUnitList(candidates);
        if(target==null)return false;
        point=target.Pos;
        return CheckCanUse(target,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        float lifeCost=LifePerWellMana>0
            ?Math.Max(0,target.MaxLife-target.Life)/LifePerWellMana:0;
        float manaCost=TargetManaPerWellMana>0
            ?Math.Max(0,target.MaxMana-target.Mana)/TargetManaPerWellMana:0;
        float requested=lifeCost+manaCost;
        if(requested<=0)return;
        float spent=Math.Min(Owner.Mana,requested);
        float scale=spent/requested;
        if(lifeCost>0)target.Heal(lifeCost*scale*LifePerWellMana);
        if(manaCost>0)target.Mana=Math.Min(target.MaxMana,
            target.Mana+manaCost*scale*TargetManaPerWellMana);
        Owner.Mana=Math.Max(0,Owner.Mana-spent);
    }
}

/// <summary>十胜石雕像生命/魔法脉冲（Arpl/Arpm）。</summary>


public sealed class RuntimeStatueReplenishAbility(bool restoresMana) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool SupportsAutoCast=>true;
    public float Amount { get; private set; }
    public int MaximumTargets { get; private set; }

    public void RefreshStatueData()
    {
        // The localized stock tables contain a translated Arpm Order string.
        // Orders are engine identifiers, so preserve the native command name.
        if(RuntimeAbilityFactory.ResolveBaseCode(ObjectData).Equals("Arpm",
                StringComparison.OrdinalIgnoreCase))OrderId="replenishmana";
        int level=Math.Max(1,Level);
        Amount=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,
            restoresMana?"DataB":"DataA",level,0));
        MaximumTargets=Math.Max(1,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataE",level,int.MaxValue));
    }

    public override void OnLevelUp()=>RefreshStatueData();
    public override void OnLevelDown()=>RefreshStatueData();
    bool Eligible(UnitLegacy unit)=>unit?.Alive==true&&!unit.Removed
        &&Owner.World.AreAllied(Owner,unit)
        &&Vec2.Dist(unit.Pos,Owner.Pos)<=ConfiguredAreaOfEffect
        &&(restoresMana?unit.Mana<unit.MaxMana-.01f:unit.Life<unit.MaxLife-.01f)
        &&CheckConfiguredTarget(unit);

    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=Owner?.Pos??default;
        if(Owner?.World==null||IsDisabled||Owner.Mana<ManaCost)return false;
        List<UnitLegacy> candidates=Owner.World.RentUnitList();
        Owner.World.CollectNearbyUnits(Owner.Pos,ConfiguredAreaOfEffect,candidates);
        bool any=false;
        for(int i=0;i<candidates.Count;i++)
            if(Eligible(candidates[i])){any=true;break;}
        Owner.World.ReturnUnitList(candidates);
        return any&&CheckCanUse(null,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||Amount<=0)return;
        List<UnitLegacy> candidates=Owner.World.RentUnitList();
        Owner.World.CollectNearbyUnits(Owner.Pos,ConfiguredAreaOfEffect,candidates);
        foreach(UnitLegacy unit in candidates.Where(Eligible)
                    .OrderBy(unit=>Vec2.Dist(unit.Pos,Owner.Pos))
                    .ThenBy(unit=>unit.SimulationId).Take(MaximumTargets))
        {
            if(restoresMana)unit.Mana=Math.Min(unit.MaxMana,unit.Mana+Amount);
            else unit.Heal(Amount);
        }
        Owner.World.ReturnUnitList(candidates);
    }
}
