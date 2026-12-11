﻿using System;
namespace ET.OpenWC3.Game;

// CAbilityChaos is a prerequisite-driven, one-way type replacement, not a spell.
// Game.dll 4ae840/4bb670 schedules 4ac3b0 once prerequisites become available.


public sealed class RuntimeChaosAbility : Ability

{
    readonly War3ObjectData _objects;
    public RuntimeChaosAbility(War3ObjectData objects) { _objects = objects; }
    bool _applied;
    public override void OnTick(float dt)
    {
        if(_applied||Level<=0||IsDisabled||Owner?.World==null
            ||!Owner.Alive||Owner.Removed||Owner.State.Paused)return;
        string destination=RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",Math.Max(1,Level));
        if(destination.Length!=4||_objects.Get(destination)==null)return;
        _applied=true;
        if(!Owner.TypeId.Equals(destination,StringComparison.OrdinalIgnoreCase))
            ET.OpenWC3.Game.UnitFactory.ReplaceType(_objects,Owner,destination);
        // 4bb100 removes the one-shot converter after applying the new type,
        // including Chaos granted dynamically rather than through abilList.
        if(Owner.Abilities.Contains(this))Owner.RemoveAbility(this);
    }
}
