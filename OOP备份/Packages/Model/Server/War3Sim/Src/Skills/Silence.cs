﻿namespace ET.OpenWC3;

// ========== 黑暗游侠 - 沉默(Silence) ==========
// Java 无独立类(Warsmash 用 abilitybuilder); WC3 原版: 点目标 AoE, 范围内敌人沉默(禁法术)
// 翻译: 点目标法术, 对范围内敌人挂 Silence 状态(时限)


public sealed class Silence : Ability
{
    public override string Name => "沉默";
    public float AreaOfEffect = 200f;
    public float SilenceDuration = 8f;
    public Silence() { OrderId = "silence"; Cooldown = 15f; ManaCost = 90f; Learnable = true; MaxLevel = 3; Level = 0; }
    public override void OnLevelUp() { SilenceDuration = 6f + 3f * Level; AreaOfEffect = 180f + 20f * Level; }

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        var w = Owner.World;
        {}
        // 对范围内敌人挂 Silence 状态 (对标 StateModBuffType.DISABLE_SPELLS)
        // 池化版(报告 B11) + 去掉多余的 .ToArray()(快照语义, 不需要再拷一份)。
        var targets = w.RentEnemiesInRange(Owner, point, AreaOfEffect);
        try
        {
            for (int i = 0; i < targets.Count; i++)
                targets[i].AddAbility(new SilenceBuff(SilenceDuration));
        }
        finally { w.ReturnEnemiesInRange(targets); }
    }
}
