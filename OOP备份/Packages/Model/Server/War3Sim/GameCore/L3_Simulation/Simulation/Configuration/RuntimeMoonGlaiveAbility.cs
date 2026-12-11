﻿using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityMoonGlaive（Amgl）：启用单位物编中配置的弹跳武器。</summary>


public sealed class RuntimeMoonGlaiveAbility : Ability
{
    readonly Dictionary<Weapon,(MissileKind kind,int count)> _weapons=new();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    public void RefreshMoonGlaive()
    {
        if(Owner==null)return;
        foreach(Weapon weapon in Owner.WeaponList)
        {
            if(!_weapons.ContainsKey(weapon)&&weapon.Kind==MissileKind.Bounce)
                _weapons[weapon]=(weapon.Kind,weapon.BounceCount);
            if(!_weapons.TryGetValue(weapon,out var configured))continue;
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
            pair.Key.Kind=MissileKind.Single;
            pair.Key.BounceCount=1;
        }
        _weapons.Clear();
    }
}
