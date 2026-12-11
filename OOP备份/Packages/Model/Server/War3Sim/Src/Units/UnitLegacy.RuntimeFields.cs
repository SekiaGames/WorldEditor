using System;
namespace ET.OpenWC3;



public sealed partial class UnitLegacy
{
    // A field edit is a delta, not a morph: preserve unrelated runtime overrides
    // and current vitals; do not replay the type-change ability lifecycle.
    public void ApplyRuntimeTemplateDelta(UnitLegacy previous, UnitLegacy template)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(template);
        using var update = new TypeUpdateScope(this);
        ApplyTypeIdentityFields(previous, template);
        ApplyTypeCombatFields(previous, template);
        ApplyTypeSpatialFields(previous, template);
        ApplyTypeVitalsFields(previous, template);
        ApplyTypeBehaviorFields(previous, template);
        WeaponSystem selfWeapons = WeaponSystemRaw;
        if (selfWeapons.Owner != null || template.WeaponSystemRaw.Owner!=null && template.WeaponSystemRaw.Weapons.Count > 0)
        {
            selfWeapons.ApplyTypeTemplateDelta(previous.WeaponSystemRaw, template.WeaponSystemRaw);
            SetWeapons(selfWeapons);
        }
        Life = Math.Min(Life, MaxLife);
        Mana = Math.Min(Mana, MaxMana);
        update.RefreshSpatialShape();
    }
}
