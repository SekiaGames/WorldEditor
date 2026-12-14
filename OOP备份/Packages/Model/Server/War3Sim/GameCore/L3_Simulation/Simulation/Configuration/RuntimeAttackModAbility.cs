﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilitySpellEffectBonus（AIsb / 闪电球、减速球）：普攻命中后按目标类别概率触发
/// UnitID 指向的效果技能；DataA 是常驻加攻，不是内置冷却。
/// </summary>


public sealed class RuntimeAttackModAbility(War3ObjectData objects) : RuntimeItemOrbAbility
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float HeroChance=>ReadChance("DataC",Math.Max(1,Level));
    public float UnitChance=>ReadChance("DataB",Math.Max(1,Level));
    public float SummonedChance=>ReadChance("DataD",Math.Max(1,Level));
    public int EnabledAttackIndex=>Math.Max(0,GetLevelInt("DataE",0,0));
    public string EffectAbilityRawcode { get { string value=GetLevelString("UnitID",0);
        return value.Length>4?value[..4]:value; } }

    float ReadChance(string field,int level)=>Math.Clamp(
        GetLevelFloat(field,0,0)/100f,0,1);

    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    protected override void ApplyOrbHit(UnitLegacy source,UnitLegacy target,float dealt)
    {
        if(dealt<=0||target?.Alive!=true||source?.World==null
            ||EffectAbilityRawcode.Length!=4)return;
        float chance=(target.Classifications&Classification.Summoned)!=0
            ?SummonedChance:target.IsHero?HeroChance:UnitChance;
        if(chance<=0||source.World.Rng.NextSingle()>=chance)return;
        Ability effect=source.Abilities.Get(EffectAbilityRawcode);
        bool temporary=effect==null;
        if(temporary)
        {
            AbilityTypeData data=objects?.GetAbility(EffectAbilityRawcode);
            if(data==null)return;
            effect=SkillRegistry.CreateAll(EffectAbilityRawcode,
                id=>objects.GetAbility(id)).FirstOrDefault();
            if(effect==null)return;
            effect=RuntimeAbilityFactory.Specialize(effect,data,objects,
                learnable:false);
            source.AddAbility(effect);
        }
        if(effect.CheckCanUse(target,target.Pos))
        {
            effect.Begin(target,target.Pos);
        }
        if(temporary&&!effect.IsCasting&&!effect.IsChanneling)
            source.RemoveAbility(effect);
    }
}
