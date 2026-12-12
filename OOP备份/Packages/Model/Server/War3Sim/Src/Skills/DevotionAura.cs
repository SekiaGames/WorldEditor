﻿using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed class DevotionAura : AuraAbility
{
    public override string Name => "虔诚光环";
    public DevotionAura() { OrderId = "devotion"; Learnable = true; MaxLevel = 3; Level = 0; AffectsAllies = true; Radius = 900f; }
    public float ArmorBonus => GetLevelFloat("Data", 1, 0f);
    public override void OnTick(float dt)
    {
        Radius = GetLevelFloat("Area", 0, 0f);
        base.OnTick(dt);
    }
    // 同 BuffID 全局单实例: 任意来源的 BHad 都参与 514410 三态合并,
    // 而不是每个圣骑士各挂一个 buff 靠 NonStack 取最大兜底。
    // Index access keeps the previous OfType/FirstOrDefault first-match order and
    // the per-candidate BuffID fallback evaluation, without boxing the list
    // enumerator on every scanned target.
    protected override AuraBuff FindExistingBuff(UnitLegacy target)
    {
        IReadOnlyList<Ability> abilities=target.Abilities.Items;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i] is DevotionAuraBuff buff&&buff.Rawcode==
                (GetLevelString("BuffID",0,"BHad") is {Length:>=4} id?id[..4]:"BHad"))
                return buff;
        return null;
    }
    protected override bool RefreshExistingBuff(AuraBuff buff,int level)
    {
        ((DevotionAuraBuff)buff).RefreshFrom(this,level);
        // 被拒绝的弱输入必须保留强 buff 的剩余计时。
        return true;
    }
}
