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
    public override void OnLevelUp()
    {
        // 物编 AHav 实测 DataA=5 / DataB=500 / DataC=20 / Dur=60(一~四级恒定),
        // 全部非零 -> 改中性值 0 行为不变; 物编缺字段则暴露为"加成 0" + 诊断日志,
        // 而不是被这里手填的数字静默掩盖(那会让配错字段的地图看起来完全正常)。
        ArmorBonus=GetLevelFloat("DataA",fallback:0f);
        HitPointBonus=GetLevelFloat("DataB",fallback:0f);
        DamageBonus=GetLevelFloat("DataC",fallback:0f);
        BuffDuration=GetLevelFloat("Dur",fallback:0f);
    }

    public override void OnLevelDown()=>OnLevelUp();

    public override bool CheckCanUse(UnitLegacy target, Vec2 point)
        => base.CheckCanUse(target, point) && Level >= 1;   // 终极需学习

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        {}
        var buff=new AvatarBuff(BuffDuration,HitPointBonus,(int)DamageBonus,ArmorBonus)
        { MagicImmunityCleanup=MagicImmunityCleanup };
        // CBuffAvatar always identifies as BHav, even with an empty AHav BuffID.
        buff.BindBuffObjectData("BHav",BuffObjectData,Level,Owner,this);
        buff.Duration=BuffDuration;
        Owner.AddAbility(buff);
    }
}
