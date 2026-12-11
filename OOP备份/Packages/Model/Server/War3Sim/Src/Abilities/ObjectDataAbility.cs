﻿using System;
namespace ET.OpenWC3;

// Ability instance backed by map object data. Its actual effect may be supplied by JASS triggers;
// the engine still owns level, mana, cooldown, range and spell event lifecycle.


public sealed class ObjectDataAbility : Ability
{
    public override void OnEffect(UnitLegacy target,Vec2 point)
        =>SpellLightningVisuals.CreateBeam(Owner?.World,Owner,target,LightningEffects);
    void NotifyInventoryChanged()
    {
        string code=(ObjectData?.GetString("code",ObjectData.BaseId)??Rawcode)?.Trim();
        if(string.Equals(code,"AInv",StringComparison.OrdinalIgnoreCase))
            Owner?.World?.Publish(new War3InventoryAbilityChanged { Unit = Owner });
    }
    public override void OnAdd()=>NotifyInventoryChanged();
    public override void OnRemove()=>NotifyInventoryChanged();
    public override void OnLevelUp()=>NotifyInventoryChanged();
    public override void OnLevelDown()=>NotifyInventoryChanged();
    public override void OnDisabledStateChanged()=>NotifyInventoryChanged();

    public override bool IntrinsicMorphPersistence
    {
        get
        {
            // CAbilityBaseSell +f0 (3fc760) returns 1 for static/dynamic sellers.
            string code=ObjectData?.GetString("code",ObjectData.BaseId)?.Trim();
            if(string.IsNullOrEmpty(code))code=Rawcode;
            return code.Equals("Asei",StringComparison.OrdinalIgnoreCase)
                ||code.Equals("Asid",StringComparison.OrdinalIgnoreCase)
                ||code.Equals("Asel",StringComparison.OrdinalIgnoreCase)
                ||code.Equals("Asud",StringComparison.OrdinalIgnoreCase);
        }
    }
    public override string Name => ObjectData?.GetString("Name",
        ObjectData.GetString("EditorName", Rawcode.Length > 0 ? Rawcode : "物编技能"))
        ?? (Rawcode.Length > 0 ? Rawcode : "物编技能");
}
