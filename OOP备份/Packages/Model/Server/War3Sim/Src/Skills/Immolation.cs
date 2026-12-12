﻿namespace ET.OpenWC3;

// ========== 恶魔猎手 - 献祭(Immolation) ==========
// 翻译自 Java CAbilityImmolation + CBuffImmolationCaster: 切换技能(toggle on/off)
// 激活: 持续消耗法力, 每周期对周围敌人造成 Fire 伤害; 法力不足自动关闭
// 框架补全: Toggle 技能(CheckBeforeQueue 切换状态不产出行为) + 持续法力消耗


public sealed class Immolation : Ability
{
    public override string Name => "献祭";
    public float DamagePerInterval = 35f;
    public float ManaDrainedPerSecond = 5f;
    public float AreaOfEffect = 160f;
    public const float DamageInterval = 1.0f;
    public bool Active;
    internal float _tickAcc, _manaAcc;

    public Immolation() { OrderId = "immolation"; Cooldown = 0; ManaCost = 0; Learnable = true; MaxLevel = 3; Level = 0; }
    public override void OnLevelUp() { DamagePerInterval = 25f + 15f * Level; }

    public override bool CheckBeforeQueue(UnitLegacy target, Vec2 point)
    {
        if (Active) Deactivate();
        else Activate();
        return false;   // 不入队
    }

    public void Activate()
    {
        Active = true;
        {}
    }
    public void Deactivate()
    {
        Active = false;
        {}
    }

    public override void OnDeath() { if (Active) Deactivate(); }
}
