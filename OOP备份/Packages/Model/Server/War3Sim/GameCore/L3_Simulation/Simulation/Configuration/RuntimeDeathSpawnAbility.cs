
﻿using System;
namespace ET.OpenWC3.Game;

// Asod/Aspd specify count in DataA and child type in DataB. They are death
// effects, never commands that an idle computer unit may repeatedly issue.


public sealed class RuntimeDeathSpawnAbility : Ability
{
    internal readonly War3ObjectData _objects;
    public RuntimeDeathSpawnAbility(War3ObjectData objects) { _objects = objects; }
    UnitDeathSpawned State()=>Owner?.EcsUnit?.GetComponent<UnitDeathSpawned>();
    internal UnitDeathSpawned EnsureState(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitDeathSpawned>()??u.AddComponent<UnitDeathSpawned>();}return s;}

}
