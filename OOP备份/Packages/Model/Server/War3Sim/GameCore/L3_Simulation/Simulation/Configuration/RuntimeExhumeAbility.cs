﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Aexh generates corpses into the wagon's corpse cargo on a timer.</summary>


public sealed class RuntimeExhumeAbility : Ability

{
    readonly War3ObjectData _objects;
    public RuntimeExhumeAbility(War3ObjectData objects) { _objects = objects; }
    float _elapsed;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int MaximumCorpses=>Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",Math.Max(1,Level),0));
    public float GenerationInterval=>RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",Math.Max(1,Level),0);
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(Owner?.Alive!=true||Owner.Removed||IsDisabled||IsTechTreeLocked||Level<1)return;
        float interval=GenerationInterval;
        if(interval<=0||MaximumCorpses<=0)return;
        _elapsed+=Math.Max(0,dt);
        if(_elapsed+.0001f<interval)return;
        _elapsed=Math.Max(0,_elapsed-interval);
        var cargo=Owner.Abilities.OfType<RuntimeMeatCargoAbility>().FirstOrDefault();
        if(cargo==null||cargo.Corpses.Count>=Math.Min(cargo.Capacity,MaximumCorpses))return;
        string id=RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",Math.Max(1,Level));
        if(string.IsNullOrWhiteSpace(id)||id=="-"||id.Length<4)return;
        UnitLegacy corpse=ET.OpenWC3.Game.UnitFactory.Create(_objects,id[..4],Owner.Team,Owner.Pos,Owner.Facing,bind:Owner.World.BindCreatedUnit);
        corpse.PlayerId=Owner.PlayerId;
        Owner.World.Spawn(corpse);
        corpse.Death.InitializeAsCorpse();
        if(!cargo.Store(corpse))Owner.World.RemoveUnitSilent(corpse);
    }
    public override void OnDeath(){_elapsed=0;base.OnDeath();}
}
