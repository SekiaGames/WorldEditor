﻿namespace ET.OpenWC3;

// ========== 山丘之王 - 雷霆震击(ThunderClap) ==========
// 翻译自 Java CAbilityThunderClap: 无目标法术, 以施法者为中心 AoE
// 对敌人造成 Universal 伤害 + 挂 SlowBuff(减速攻速/移速)


public sealed class ThunderClap : Ability
{
    public override string Name => "雷霆震击";
    public float Damage = 70f, AreaOfEffect = 250f;
    public float AtkSpdReduce = 0.25f, MoveReduce = 0.5f;   // 减攻速25%/移速50%
    public float SlowDuration = 5f;
    public ThunderClap() { OrderId = "thunderclap"; Cooldown = 6f; ManaCost = 90f; Learnable = true; MaxLevel = 3; Level = 0; }
    public override void OnLevelUp() { Damage = 50f + 30f * Level; }

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        var w = Owner.World;
        {}
        // 对标 doEffect: 以施法者为中心, 对非盟友敌人造成 Universal 伤害 + SlowBuff
        // 池化版(报告 B11) + 去掉多余的 .ToArray(): EnemiesInRange 返回的已是
        // 独立快照, 再 ToArray() 等于既分配 List 又分配数组, 纯浪费。
        var targets = w.RentEnemiesInRange(Owner, Owner.Pos, AreaOfEffect);
        try
        {
            for (int i = 0; i < targets.Count; i++)
            {
                UnitLegacy e = targets[i];
                e.TakeDamage(new DamageData { Source = Owner, Amount = Damage, AttackType = AttackType.Spells,
                    DamageType = DamageType.Universal, WeaponSound = WeaponSound.Whoknows });
                if (e.Alive) e.AddAbility(new SlowBuff(SlowDuration, AtkSpdReduce, MoveReduce));
            }
        }
        finally { w.ReturnEnemiesInRange(targets); }
    }
}
