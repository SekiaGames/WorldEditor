using System;
namespace ET.OpenWC3.Game;

// CAbilityChaos is a prerequisite-driven, one-way type replacement, not a spell.
// Game.dll 4ae840/4bb670 schedules 4ac3b0 once prerequisites become available.


public sealed class RuntimeChaosAbility : Ability

{
    internal readonly War3ObjectData _objects;
    public RuntimeChaosAbility(War3ObjectData objects) { _objects = objects; }
    internal bool Applied;
}
