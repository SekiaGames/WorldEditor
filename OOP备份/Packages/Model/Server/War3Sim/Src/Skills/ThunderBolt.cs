﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3;

// ========== 山丘之王 - 雷霆一击(ThunderBolt) ==========
// 翻译自 Java CAbilityThunderBolt: 目标法术, 发射投射物, 命中→魔法伤害+眩晕


public sealed class ThunderBolt : Ability
{
    const string FallbackMissileArt=
        @"Abilities\Spells\Human\StormBolt\StormBoltMissile.mdl";
    public override string Name => "雷霆一击";
    public float Damage = 100f;
    public float StunDuration = 3f;
    public float ProjectileSpeed = 900f;
    public override IReadOnlyList<string> RuntimePreloadArts=>
        string.IsNullOrWhiteSpace(MissileArt)
            ?new[]{FallbackMissileArt}:Array.Empty<string>();
    public ThunderBolt() { OrderId = "thunderbolt"; Cooldown = 8f; ManaCost = 75f; CastRange = 600f; Learnable = true; MaxLevel = 3; Level = 0; }
    public override void OnLevelUp() { Damage = 75f + 50f * Level; }   // L1=125 L2=175 L3=225

    public override bool CheckCanTarget(UnitLegacy target, Vec2 point)
        => target != null && target.Alive && target.CanBeTargetedBy(Owner,
            (HasConfiguredTargets?ConfiguredTargets:TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy)
                |TargetFlags.NonMagicImmune|TargetFlags.Vulnerable,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        if (target == null || !target.Alive) return;
        {}
        // 发射投射物, 命中回调: 伤害(LIGHTNING) + 眩晕 Buff (对标 doEffect + onHit)
        War3AbilityMissileOps.Create(Owner.World, Owner,target,
            string.IsNullOrWhiteSpace(MissileArt)?FallbackMissileArt:MissileArt,
            MissileSpeed>0?MissileSpeed:ProjectileSpeed,MissileArc,
            (world,tgt) =>
        {
            if (!tgt.Alive || tgt.MagicImmune || tgt.Invulnerable) return;
            tgt.TakeDamage(new DamageData { Source = Owner, Amount = Damage, AttackType = AttackType.Spells,
                DamageType = DamageType.Magic, WeaponSound = WeaponSound.Whoknows });
            if (tgt.Alive) tgt.AddAbility(new StunBuff(StunDuration));
        });
    }
}
