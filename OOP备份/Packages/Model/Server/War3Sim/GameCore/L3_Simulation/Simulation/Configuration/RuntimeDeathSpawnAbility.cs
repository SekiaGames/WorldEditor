
﻿using System;
namespace ET.OpenWC3.Game;

// Asod/Aspd specify count in DataA and child type in DataB. They are death
// effects, never commands that an idle computer unit may repeatedly issue.


public sealed class RuntimeDeathSpawnAbility : Ability
{
    readonly War3ObjectData _objects;
    public RuntimeDeathSpawnAbility(War3ObjectData objects) { _objects = objects; }
    UnitDeathSpawned State()=>Owner?.EcsUnit?.GetComponent<UnitDeathSpawned>();
    UnitDeathSpawned Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitDeathSpawned>()??u.AddComponent<UnitDeathSpawned>();}return s;}
    public override void OnTick(float dt){var s=Ensure();if(s!=null)s.Done=false;} // a revived owner may die again
    public override void OnDeath()
    {
        base.OnDeath();
        UnitDeathSpawned state=Ensure();
        if(state==null)return;
        if(state.Done||IsDisabled||Level<=0||Owner?.World==null||Owner.Removed)return;
        state.Done=true;
        string id=RuntimeAbilityNumbers.ReadString(ObjectData,"DataB",Math.Max(1,Level));
        if(id.Length!=4||_objects.Get(id)==null)return;
        int count=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",Math.Max(1,Level),0));
        for(int i=0;i<count;i++)
        {
            float angle=Owner.Facing+MathF.Tau*i/Math.Max(1,count);
            RuntimeAbilityFactory.SpawnSummoned(_objects,Owner,id,
                Owner.Pos+new Vec2(MathF.Cos(angle),MathF.Sin(angle))*64,0);
        }
    }
}
