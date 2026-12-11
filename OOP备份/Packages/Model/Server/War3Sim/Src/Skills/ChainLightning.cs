﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3;

// AOcl 原生闪电链：DataA 伤害、DataB 目标数、DataC 每跳衰减、Area 跳跃范围。


public sealed class ChainLightning : Ability
{
    internal const TargetFlags AllowedTargets = TargetFlags.Ground
        | TargetFlags.Air | TargetFlags.Enemy | TargetFlags.NonMagicImmune
        | TargetFlags.Vulnerable;
    const string FallbackMissileArt=
        @"Abilities\Spells\Orc\LightningBolt\LightningBoltMissile.mdl";

    public override string Name=>ObjectData?.GetString("Name","闪电链")??"闪电链";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    protected override bool SpawnTargetArtsOnCast=>false;
    public float Damage { get; private set; }
    public int TargetCount { get; private set; }
    public float DamageReduction { get; private set; }
    public float Decay=>Math.Clamp(1-DamageReduction,0,1);
    public float JumpRange { get; private set; }
    public string LightningMissileArt=>string.IsNullOrWhiteSpace(MissileArt)
        ?FallbackMissileArt:MissileArt;
    public override IReadOnlyList<string> RuntimePreloadArts=>
        new[]{LightningMissileArt};

    public ChainLightning()
    {
        OrderId="chainlightning";
        Learnable=true;
        MaxLevel=3;
        Level=0;
    }
    public void RefreshChainLightningData()
    {
        // DotA's A020 only raises PAD. PAD creates e02C, adds A1FM and orders
        // that payload ability to cast; inherited AOcl damage must not also run.
        bool isDotaArcLightningCarrier=Rawcode.Equals("A020",
            StringComparison.OrdinalIgnoreCase);
        Damage=isDotaArcLightningCarrier?0:Math.Max(0,ReadData("DataA"));
        TargetCount=Math.Max(0,(int)ReadData("DataB"));
        DamageReduction=Math.Max(0,ReadData("DataC"));
        JumpRange=Math.Max(0,ConfiguredAreaOfEffect);
    }
    float ReadData(string field)
    {
        // Numeric SLK columns are Data{level}{slot}; Data31 is level-three
        // damage, not level-one DataC. Missing slots must retain zero.
        return GetLevelFloat(field);
    }
    public override void OnLevelUp()=>RefreshChainLightningData();
    public override void OnLevelDown()=>RefreshChainLightningData();
    public override bool CheckCanTarget(UnitLegacy target, Vec2 point)
        => target != null && target.Alive && NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)&&target.CanBeTargetedBy(Owner,
            ChainTargets,useHeroSpellRules:true);
    public TargetFlags ChainTargets => HasConfiguredTargets
        ? ConfiguredTargets
        : AllowedTargets;
    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        RefreshChainLightningData();
        if(!CheckTarget(target,point)||Damage<=0||TargetCount<=0)return;
        {}
        War3ChainLightningOps.Begin(Owner.World,Owner,target,Damage,
            Decay,JumpRange,TargetCount,LightningMissileArt,
            MissileSpeed>0?MissileSpeed:1500,ChainTargets,ToSpellTargetSnapshot(),
            LightningEffects,TargetArts,TargetAttachments);
    }
}
