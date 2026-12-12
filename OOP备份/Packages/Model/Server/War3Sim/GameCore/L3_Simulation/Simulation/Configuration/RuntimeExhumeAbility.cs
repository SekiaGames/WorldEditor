using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Aexh generates corpses into the wagon's corpse cargo on a timer.</summary>


public sealed class RuntimeExhumeAbility : Ability

{
    internal readonly War3ObjectData _objects;
    public RuntimeExhumeAbility(War3ObjectData objects) { _objects = objects; }
    internal float Elapsed;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int MaximumCorpses=>Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",Math.Max(1,Level),0));
    public float GenerationInterval=>RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",Math.Max(1,Level),0);
    public override void OnDeath(){Elapsed=0;base.OnDeath();}
}
