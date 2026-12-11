using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>Abof: one area per artillery landing, retaining launch-time values.</summary>


public sealed class RuntimeBurningOilAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool IsPassive=>true;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void PrepareAttack(UnitLegacy target)
    {
        if(Owner?.World==null||Level<=0||IsDisabled)return;
        UnitBurningOilAttack oil=War3UnitBridge.GetOrAddBurningOil(Owner);
        if(oil==null)return;
        oil.Objects=objects;
        oil.Ability=this;
        oil.Targets=ConfiguredTargets;
        oil.Radius=ConfiguredAreaOfEffect;
        oil.Duration=GetLevelFloat("Dur");
        oil.FullDuration=GetLevelFloat("HeroDur");
        oil.FullDamage=GetLevelFloat("DataA");
        oil.FullInterval=GetLevelFloat("DataB");
        oil.HalfDamage=GetLevelFloat("DataC");
        oil.HalfInterval=GetLevelFloat("DataD");
        oil.BuildingFactor=GetLevelFloat("DataE");
        oil.Illusion=Owner.IsIllusion;
        oil.BuffId=BuffRawcodes.Count>0?BuffRawcodes[0]:"Bbof";
        oil.Level=Math.Max(1,Level);
        oil.Art=AreaEffectArts.Count>0?AreaEffectArts[0]:SpecialArts.Count>0?SpecialArts[0]:"";
        return;
    }

}
