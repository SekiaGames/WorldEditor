﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Faerie Fire（Afae）：降低护甲并使隐形目标处于被探测状态。</summary>


public sealed class RuntimeFaerieFireAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public bool AlwaysAutocast { get; private set; }
    public float ArmorReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string FaerieFireBuffRawcode { get; private set; }="";

    public void RefreshFaerieFireData()
    {
        int level=Math.Max(1,Level);
        ArmorReduction=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        AlwaysAutocast=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0)!=0;
        NormalDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0);
        HeroDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration);
        FaerieFireBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshFaerieFireData();
    public override void OnLevelDown()=>RefreshFaerieFireData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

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

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        float duration=target.UsesHeroSpellRules?HeroDuration:NormalDuration;
        var existing=target.Abilities.OfType<RuntimeFaerieFireBuff>()
            .FirstOrDefault(buff=>buff.Rawcode.Equals(FaerieFireBuffRawcode,
                StringComparison.OrdinalIgnoreCase));
        if(existing!=null)
        {
            // 5a9960 dispatches +360 on the same Buff; 5d5420 replaces armor
            // after generic source/player and only-extending duration refresh.
            existing.Refresh(ArmorReduction,duration,Owner,this);return;
        }
        var buff=new RuntimeFaerieFireBuff(ArmorReduction);
        BuffTypeData data=objects?.GetBuff(FaerieFireBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(FaerieFireBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(FaerieFireBuffRawcode,ObjectData,
            Math.Max(1,Level));
        // 5b95e0 uses 5e38f0 (heroes and resistant skin), retaining signed values.
        buff.Caster=Owner;buff.SourceAbility=this;
        buff.Duration=duration;
        buff.Permanent=buff.Duration<=0;
        target.AddAbility(buff);
    }

    static string Normalize(string rawcode)=>string.IsNullOrWhiteSpace(rawcode)
        ||rawcode=="-"?"":rawcode.Length>4?rawcode[..4]:rawcode;
}



sealed class RuntimeFaerieFireBuff : Buff
{
    readonly float armorReduction;
    public RuntimeFaerieFireBuff(float armorReduction) { this.armorReduction = armorReduction; _positive = false; }
    float _appliedArmor;
    bool _detectApplied;
    int _detectionPlayer;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Faerie Fire")??"Faerie Fire";

    public void Refresh(float reduction,float duration,UnitLegacy caster,Ability source)
    {
        ApplyPlayerVisibility(caster?.PlayerId??Owner.PlayerId);
        Owner.ArmorBonus=ET.StandalonePathing.Core.NativeSoftFloat.Add(Owner.ArmorBonus,_appliedArmor);
        _appliedArmor=reduction;
        Owner.ArmorBonus=ET.StandalonePathing.Core.NativeSoftFloat.Add(Owner.ArmorBonus,-_appliedArmor);
        Caster=caster;SourceAbility=source;
        if(duration<=0)
        {
            Duration=duration;Permanent=true;RefreshExpiration();return;
        }
        float remaining=Permanent?0:RemainingSeconds;
        Permanent=false;
        if(duration>remaining){Duration=duration;RefreshExpiration();}
    }

    protected override void OnBuffAdd()
    {
        _appliedArmor=armorReduction;
        Owner.ArmorBonus-=_appliedArmor;
        // 512d60 binds per-player visibility and detection; 5147e0 transfers
        // both references when the source player changes.
        ApplyPlayerVisibility(Caster?.PlayerId??Owner.PlayerId);
    }

    protected override void OnBuffRemove()
    {
        Owner.ArmorBonus+=_appliedArmor;
        if(_detectApplied)
        {
            Owner.RemoveAbilityDetection(_detectionPlayer);
            Owner.RemoveAbilityVision(_detectionPlayer);
        }
        _appliedArmor=0;
        _detectApplied=false;
    }

    void ApplyPlayerVisibility(int player)
    {
        if(_detectApplied&&_detectionPlayer==player)return;
        if(_detectApplied)
        {
            Owner.RemoveAbilityDetection(_detectionPlayer);
            Owner.RemoveAbilityVision(_detectionPlayer);
        }
        Owner.AddAbilityDetection(player);Owner.AddAbilityVision(player);
        _detectionPlayer=player;_detectApplied=true;
    }
}
