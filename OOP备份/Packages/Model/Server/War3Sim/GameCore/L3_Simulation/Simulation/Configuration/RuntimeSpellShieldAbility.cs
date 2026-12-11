﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilitySpellShield（ANss）：冷却就绪时拦截一次敌方单位目标法术。
/// 友军法术不触发，保留 DotA 用同阵营 dummy 刷新图标/状态的 JASS 契约。
/// </summary>


public sealed class RuntimeSpellShieldAbility : Ability
{
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    public void RefreshSpellShieldData()
    {
        // ANss 没有专属 Data 字段；通用 BindObjectData 已读取 Cool/Buff/Art。
    }
    public override void OnLevelUp()=>RefreshSpellShieldData();
    public override void OnLevelDown()=>RefreshSpellShieldData();

    public override bool TryBlockIncomingAbility(Ability ability)
    {
        UnitLegacy caster=ability?.Owner;
        if(Owner?.Alive!=true||Owner.IsIllusion||caster==null||!NativeSpellTargetRules.IsMagicalEffect(ability.ToSpellTargetSnapshot())
            ||(Owner.World?.AreAllied(Owner,caster)??caster.Team==Owner.Team)
            ||CdRemaining>0||Level<1)return false;
        CdRemaining=Math.Max(0,Cooldown);
        foreach(string model in CasterArts)
            SpawnAttachedArt(model,Owner,CasterAttachments,1.2f);
        return true;
    }
}
