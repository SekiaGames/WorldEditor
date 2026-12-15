using System;
namespace ET.OpenWC3.Game;

/// <summary>Asal: convert attack damage against completed hostile structures into resource income.</summary>


public sealed class RuntimePillageAbility : Ability
{
    readonly War3ObjectData _objects;
    public RuntimePillageAbility(War3ObjectData objects) { _objects = objects; }
    public War3TypeData UnitData(string typeId)=>_objects.Get(typeId);
}
