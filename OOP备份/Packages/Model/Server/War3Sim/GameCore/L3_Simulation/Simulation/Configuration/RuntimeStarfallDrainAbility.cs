using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

// CAbilityStarfallDrain and CAbilityMonsoonDrain have identical initializer and
// phase-dispatch entries (57f3e0/587930); their class/rawcode identities differ.

public sealed class RuntimeStarfallDrainAbility : RuntimeMonsoonDrainAbility
{
    internal RuntimeStarfallDrainAbility(RuntimeMonsoonAbility.Payload payload,bool building,float initial)
        :base(payload,building,initial) { }
}
