﻿namespace ET.OpenWC3;



public sealed class Charm : Ability
{
    public override string Name => "魅惑";
    public int MaximumCreepLevel = 5;
    public Charm() { OrderId = "charm"; Cooldown = 45f; ManaCost = 125f; CastRange = 700f; Learnable = true; Ultimate = true; MaxLevel = 3; Level = 0; }
    public override void OnLevelUp() { MaximumCreepLevel = 3 + 2 * Level; }   // L1=5 L2=7 L3=9

    public bool CheckCanTarget(UnitLegacy caster, UnitLegacy target)
    {
        if (target == null || !target.Alive) return false;
        if (target.IsHero) return false;        // 英雄不可魅惑
        if (target.Team == caster.Team) return false;   // 已是己方
        return true;   // 简化: 不查 creep level(无 unitType.level)
    }

    public override bool CheckCanTarget(UnitLegacy target, Vec2 point) => CheckCanTarget(Owner, target);

    public override void OnEffect(UnitLegacy target, Vec2 point)
    {
        if (target == null || !target.Alive) return;
        var w = Owner.World;
        {}
        target.Team = Owner.Team;
        target.ForceIssue(new COrder(851972));  // 走统一行为结束/队列取消生命周期
    }
}
