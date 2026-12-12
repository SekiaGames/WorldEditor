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
    float _tickAcc, _manaAcc;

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

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if (!Active || Level < 1) return;
        _manaAcc += dt;
        float drain = ManaDrainedPerSecond * _manaAcc;
        if (drain >= 1f) { Owner.Mana -= drain; _manaAcc = 0; }
        if (Owner.Mana <= 0) { Owner.Mana = 0; Deactivate(); return; }
        _tickAcc += dt;
        if (_tickAcc >= DamageInterval)
        {
            _tickAcc -= DamageInterval;
            var w = Owner.World;
            // 池化版(报告 B11): 立即遍历完即归还, 列表不逃逸。
            var targets = w.RentEnemiesInRange(Owner, Owner.Pos, AreaOfEffect);
            try
            {
                for (int i = 0; i < targets.Count; i++)
                    targets[i].TakeDamage(new DamageData { Source = Owner, Amount = DamagePerInterval,
                        AttackType = AttackType.Spells, DamageType = DamageType.Magic, WeaponSound = WeaponSound.Whoknows });
            }
            finally { w.ReturnEnemiesInRange(targets); }
        }
    }

    public override void OnDeath() { if (Active) Deactivate(); }
}
