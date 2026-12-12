﻿using System;
namespace ET.OpenWC3;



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
        Owner.AddAbility(new WhirlWindCasterBuff(this, BuffDuration));
    }
}
