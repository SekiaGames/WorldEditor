﻿using System;
namespace ET.OpenWC3;

// 圣光术 (CAbilityHolyBolt; 原版目标取证 Tool/Research/HolyBoltTargeting/README.md)
// 5c5210 的关系输入是 passive alliance 与 shared spells；表值 1 治疗、-1 亡灵伤害。
// 可复现目标取证：Tool/Research/HolyBoltTargeting/probe.py。


public sealed class HolyLight : Ability
{
    public override string Name => ObjectData?.GetString("Name", "圣光术") ?? "圣光术";
    public override AbilityTargetMode TargetMode => AbilityTargetMode.Unit;
    public float HealAmount = 200f;   // 按等级 (物编 DataA=200/400/600)

    // 原版 AHhb: DataA=200/400/600, Cool=5, Cost=65, Rng=800
    public HolyLight() { OrderId = "holybolt"; Cooldown = 5f; ManaCost = 65f; CastRange = 800f; Learnable = true; MaxLevel = 3; Level = 0; }

    public override void OnLevelUp() => RefreshHolyLightData();
    public override void OnLevelDown() => RefreshHolyLightData();

    void RefreshHolyLightData()
    {
        // 物编 AHhb 实测 DataA1~4 = 200/400/600/600, 均非零 -> 改中性值 0 行为不变。
        HealAmount=Math.Max(0,GetLevelFloat("DataA",fallback:0f));
    }

    // Original 5ad1f0 -> 5ac6f0: shared-spells immunity exception, injured
    // non-illusion healing recipients, vulnerable damage recipients.
    public bool CheckCanTarget(UnitLegacy caster, UnitLegacy target)
    {
        return DualEffectTargetRules.Matches(caster,target,HasConfiguredTargets?ConfiguredTargets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Organic|TargetFlags.NotSelf
                |TargetFlags.NonAncient|TargetFlags.Vulnerable|TargetFlags.Invulnerable,ability:this);
    }

    public override bool CheckCanTarget(UnitLegacy target, Vec2 point) => CheckCanTarget(Owner, target);

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        if (!CheckCanTarget(Owner,target)) return;
        var w = Owner.World;
        if (DualEffectTargetRules.Effect(Owner,target)==-1)
        {
            // 5b9fc0 constructs a stack damage packet with 685690 and calls
            // target +120 immediately. This is not an allocated missile.
            target.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(HealAmount,2f),
                AttackType=AttackType.Spells,
                DamageType=DamageType.Divine,
                WeaponSound=WeaponSound.Whoknows,
                NotifyInvulnerableSpellHit=true,
            });
        }
        else
        {
            {}
            target.Heal(ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(HealAmount,
                target.Ethereal?w.GameplayConfigOrNull?.EtherealHealBonus??1f:1f));
        }
    }

}
