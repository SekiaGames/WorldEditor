﻿using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityMoonGlaive（Amgl）：启用单位物编中配置的弹跳武器。</summary>


public sealed class RuntimeMoonGlaiveAbility : Ability
{
    readonly Dictionary<int,(MissileKind kind,int count)> _weapons=new();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    public void RefreshMoonGlaive()
    {
        if(Owner==null)return;
        for(int index=0;index<Owner.WeaponList.Count;index++)
        {
            ref Weapon weapon=ref Owner.WeaponAt(index);
            if(!_weapons.ContainsKey(index)&&weapon.Kind==MissileKind.Bounce)
                _weapons[index]=(weapon.Kind,weapon.BounceCount);
            if(!_weapons.TryGetValue(index,out var configured))continue;
            weapon.Kind=Level>0?configured.kind:MissileKind.Single;
            weapon.BounceCount=Level>0?configured.count:1;
        }
    }
    public override void OnAdd()=>RefreshMoonGlaive();
    public override void OnSpawn()=>RefreshMoonGlaive();
    public override void OnLevelUp()=>RefreshMoonGlaive();
    public override void OnLevelDown()=>RefreshMoonGlaive();
    public override void OnRemove()
    {
        foreach(var pair in _weapons)
        {
            ref Weapon weapon=ref Owner.WeaponAt(pair.Key);
            weapon.Kind=MissileKind.Single;
            weapon.BounceCount=1;
        }
        _weapons.Clear();
    }
}
