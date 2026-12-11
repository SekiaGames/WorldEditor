﻿using System;
namespace ET.OpenWC3;

// ========== 剑圣 - 剑刃风暴(WhirlWind) ==========
// 翻译自 Java CAbilityWhirlWind + CBuffWhirlWindCaster: 无目标法术, 自身时限 Buff
// Buff onTick 周期 AoE 伤害 + 魔免 + 缴械 (对标 CBuffWhirlWindCaster)


public sealed class WhirlWind : Ability
{
    public override string Name => ObjectData?.GetString("Name","剑刃风暴")??"剑刃风暴";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    // 三个字段的真实值一律来自物编(见 RefreshWhirlWindData), 字段初值取中性值,
    // 避免"构造完成但还没Refresh"这一瞬间被当成有效数值使用。
    public float DamagePerSecond;
    public float AreaOfEffect;
    public float BuffDuration;
    // Native CRT 011960 initializes the pulse frequency to five per second.
    public const float DamageInterval = 0.2f;
    // 原版 AOww(AbilityData.slk) 实测: levels=1, DataA=110/150/150/150,
    // Dur=7/5/5/5, HeroDur=5, Area=200(一~四级恒定), Cool=240, Cost=250。
    //
    // ★ 纠正旧注释"Area 字段原版为空(必须给固定兜底)": 实测 Area1~4 = 200,
    //   字段**存在**。它之所以没被读到, 是旧 slk 用 Data11 命名而读取层只按
    //   "AreaN" 查; 现已由 Ability.RefreshLevelData 统一读取并配了缺字段告警。
    //   因此硬编码的 250f 半径兜底可以退休 —— 它与物编真实值 200 本身就冲突,
    //   且作用是"读不到就静默按 250 打", 恰好掩盖配置问题。
    public WhirlWind() { OrderId = "whirlwind"; Cooldown = 240f; ManaCost = 250f; Learnable = true; Ultimate = true; MaxLevel = 1; Level = 0; }
    public override void OnLevelUp()=>RefreshWhirlWindData();
    public override void OnLevelDown()=>RefreshWhirlWindData();

    void RefreshWhirlWindData()
    {
        // 物编 AOww 实测 DataA1~4 = 110/150/150/150(每秒伤害), Dur1~4 = 7/5/5/5,
        // HeroDur1~4 = 5(恒定), 均非零 -> 改中性值 0 行为不变。
        // 旧 fallback 110/7 是把"1 级值"当通用值: 2 级以上(150/5)一旦物编读不到
        // 就会退回 1 级的 110/7, 数值上完全说得过去, 排查时无从发现。
        DamagePerSecond=Math.Max(0,GetLevelFloat("Data",1,0f));
        // This is the caster's channel duration, not a disable on a hero target.
        // AOww uses Dur even though the caster itself is a hero.
        BuffDuration=Math.Max(0,GetLevelFloat("Dur",0,0f));
        // 物编 AOww 的 Area1~4 实测= 200(一~四级恒定), 由 RefreshLevelData 读入
        // ConfiguredAreaOfEffect; 读不到就是 0(半径 0 = 不结算 AoE) + 诊断日志。
        AreaOfEffect=Math.Max(0,ConfiguredAreaOfEffect);
    }

    public override bool CheckCanUse(UnitLegacy target, Vec2 point)
        => base.CheckCanUse(target, point) && Level >= 1;

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        {}
        // 对标 doEffect: 授予 CBuffWhirlWindCaster(周期 AoE + 魔免 + 缴械)
        Owner.AddAbility(new WhirlWindCasterBuff(this, BuffDuration));
    }
}
