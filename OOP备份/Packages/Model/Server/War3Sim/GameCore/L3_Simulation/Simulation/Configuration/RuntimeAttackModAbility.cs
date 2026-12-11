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
    public float HeroChance { get; private set; }
    public float UnitChance { get; private set; }
    public float SummonedChance { get; private set; }
    public int EnabledAttackIndex { get; private set; }
    public string EffectAbilityRawcode { get; private set; }="";

    public void RefreshAttackModData()
    {
        int level=Math.Max(1,Level);
        RefreshDamageBonus(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        UnitChance=ReadChance("DataB",level);
        HeroChance=ReadChance("DataC",level);
        SummonedChance=ReadChance("DataD",level);
        EnabledAttackIndex=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataE",level,0));
        EffectAbilityRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(EffectAbilityRawcode.Length>4)
            EffectAbilityRawcode=EffectAbilityRawcode[..4];
    }

    float ReadChance(string field,int level)=>Math.Clamp(
        RuntimeAbilityNumbers.ReadFloat(ObjectData,field,level,0)/100f,0,1);

    public override void OnLevelUp()=>RefreshAttackModData();
    public override void OnLevelDown()=>RefreshAttackModData();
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
