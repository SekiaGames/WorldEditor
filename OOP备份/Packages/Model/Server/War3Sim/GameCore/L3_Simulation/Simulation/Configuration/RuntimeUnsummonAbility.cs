﻿using System;
namespace ET.OpenWC3.Game;

// CAbilityUnsummon +3f0 -> 5657e0 -> 565810. Generic spell admission still
// owns configured targets, life/ownership and cast timing around this check.


public sealed class RuntimeUnsummonAbility : Ability
{
    // Stock Auns has Rng1="-". The native scalar/cache range is zero
    // (3fa850 -> 3fa330), not Ability's unconfigured unlimited range.
    // Authored map ranges still replace this fallback during data binding.
    public RuntimeUnsummonAbility()=>CastRange=0f;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??"Unsummon";
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;

    internal static int NativeTargetError(bool constructing,bool completed,
        Func<bool> existingBuff,Func<int> race)
    {
        if(constructing&&!completed)return 0x31;
        if(existingBuff())return 0xa1;
        return race()==3?0:0x30;
    }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target?.Alive==true&&!target.Removed
            &&NativeTargetError(target.Abilities.Get<ConstructionProgress>()!=null,false,
                ()=>target.Abilities.Get<RuntimeGoldMineDepletion>()!=null,
                ()=>target.RaceId)==0;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        // 5926e0 creates the Buns process on the target. The world binding
        // owns resource state and the process survives the caster's orders.
        Owner.World?.Publish(new War3StartUnsummonRequest { Target = target });
    }
}
