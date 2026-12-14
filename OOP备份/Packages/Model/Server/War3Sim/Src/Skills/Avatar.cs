﻿using System;
namespace ET.OpenWC3;

// ========== 山丘之王 - 天神下凡(Avatar) ==========
// 翻译自 Java CAbilityAvatar + CBuffAvatar: 无目标法术, 自身时限 Buff(+HP/+伤害/+护甲+魔免)


public sealed class Avatar : Ability
{
    public override string Name => "天神下凡";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public IRuntimeObjectData BuffObjectData { get; set; }
    public Action<UnitLegacy> MagicImmunityCleanup { get; set; }
    public float BuffDuration = 60f;
    public float DamageBonus = 20f;
    public float ArmorBonus = 5f;
    public float HitPointBonus = 500f;
    public Avatar() { OrderId = "avatar"; Cooldown = 180f; ManaCost = 150f; Learnable = true; Ultimate = true; MaxLevel = 1; Level = 0; }



    public override bool CheckCanUse(UnitLegacy target, Vec2 point)
        => base.CheckCanUse(target, point) && Level >= 1;   // 终极需学习


}
