﻿namespace ET.OpenWC3;

// ========== W 嗜血术: 主动增益, 授予目标限时 Buff (对标 §7.3/§8.4 Buff→属性聚合) ==========


public sealed class Bloodlust : Ability
{
    public override string Name => "嗜血术";
    public Bloodlust() { OrderId = "bloodlust"; Cooldown = 6f; ManaCost = 50f; CastRange = 600f; Learnable = true; MaxLevel = 3; Level = 0; }
    public override bool CheckCanTarget(UnitLegacy target, Vec2 point)
        => target == null || (target.Alive && target.Team == Owner.Team);
    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        var t = (target != null && target.Alive) ? target : Owner;
        var old = t.GetAbility<BloodlustBuff>();
        if (old != null) t.RemoveAbility(old);           // 刷新(移除旧的会精确撤销其增量)
        t.AddAbility(new BloodlustBuff { Duration = 8f, AtkSpd = 0.2f + 0.1f * Level, MoveSpd = 25f * Level });
        {}
    }
}
