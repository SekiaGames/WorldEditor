using ET.OpenWC3.Pathing;
﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Faerie Fire（Afae）：降低护甲并使隐形目标处于被探测状态。</summary>


public sealed class RuntimeFaerieFireAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public bool AlwaysAutocast=>GetLevelFloat("DataB",0,0)!=0;
    public float ArmorReduction=>GetLevelFloat("DataA",0,0);
    public float NormalDuration=>GetLevelFloat("Dur",0,0);
    public float HeroDuration=>GetLevelFloat("HeroDur",0,NormalDuration);
    public string FaerieFireBuffRawcode=>Normalize(GetLevelString("BuffID",0));
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if((targets&TargetRules.Relations)==0)
                targets|=TargetFlags.Enemy;
            if((targets&TargetRules.Shapes)==0)
                targets|=TargetFlags.Ground|TargetFlags.Air;
            return targets|TargetFlags.Alive|TargetFlags.Vulnerable;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||IsTechTreeLocked||CdRemaining>0||Owner.Mana<ManaCost)return false;
        bool ai=Owner.World.ComputerSpellAi(Owner.PlayerId);
        float range=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(Owner.DefaultAcquisitionRange,
            CastRange,ai,Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);
        float bestDistance=float.PositiveInfinity;
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.InCastRange(Owner,range))
        {
            if(candidate.Removed||!CheckTarget(candidate,candidate.Pos)||Owner.DistanceTo(candidate)>range
                ||candidate.MaxLife<=0||ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(candidate.Life,candidate.MaxLife)<=.1f
                ||Owner.World.AreAllied(Owner,candidate)&&!Owner.World.SharedSpellsQuery(Owner,candidate)
                ||candidate.Abilities.OfType<Buff>().Any(buff=>buff is RuntimeFaerieFireBuff
                    ||buff.Rawcode.Equals(FaerieFireBuffRawcode,StringComparison.OrdinalIgnoreCase)))continue;
            // 5cc1b0 DataB bypasses the attack branch. Otherwise 651510/478460
            // requires an enabled attack ability and its current HELP_RESPONSE target.
            if(!AlwaysAutocast&&(candidate.Disarmed||!candidate.WeaponList.Any(w=>w.Enabled)
                ||candidate.CurrentTarget() is not { Removed:false } attacked
                ||!Owner.World.HelpResponseQuery(Owner,attacked)))continue;
            Vec2 candidatePoint=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(candidatePoint.X,candidatePoint.Y));
            if(target!=null&&distance>=bestDistance)continue;
            target=candidate;bestDistance=distance;
        }
        point=target?.Pos??default;return target!=null&&CheckCanUse(target,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>FaerieFireAbilitySystem.OnEffect(this,target,point);


    static string Normalize(string rawcode)=>string.IsNullOrWhiteSpace(rawcode)
        ||rawcode=="-"?"":rawcode.Length>4?rawcode[..4]:rawcode;
}



sealed class RuntimeFaerieFireBuff : Buff
{
    readonly float armorReduction;
    public RuntimeFaerieFireBuff(float armorReduction)
    {
        this.armorReduction = armorReduction;
        _positive = false;
    }

    internal float InitialArmorReduction=>armorReduction;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Faerie Fire")??"Faerie Fire";

    public void Refresh(float reduction,float duration,UnitLegacy caster,Ability source)=>
        FaerieFireBuffSystem.Refresh(this,reduction,duration,caster,source);

    protected override void OnBuffAdd()=>FaerieFireBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>FaerieFireBuffSystem.OnBuffRemove(this);

    internal void RefreshFaerieFireExpiration()=>RefreshExpiration();
}
