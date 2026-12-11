﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Game.dll item restoration family: AIhe/AIma/AIre and their area variants.
/// DataA is life for AIhe, mana for AIma, and life for AIre; AIre DataB is mana.
/// </summary>

public sealed class RuntimeItemRestoreAbility(bool restoresLife,bool restoresMana,
    bool area) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float LifeRestored { get; private set; }
    public float ManaRestored { get; private set; }
    public bool IsArea=>area;
    protected override bool SpawnTargetArtsOnCast=>false;

    public void RefreshRestoreData()
    {
        int level=Math.Max(1,Level);
        float dataA=Math.Max(0,ReadRestoreField("DataA",level));
        LifeRestored=restoresLife?dataA:0;
        ManaRestored=restoresMana?(restoresLife
            ?Math.Max(0,ReadRestoreField("DataB",level))
            :dataA):0;
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive;
    }

    public override void OnLevelUp()=>RefreshRestoreData();
    public override void OnLevelDown()=>RefreshRestoreData();

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
    {
        if(Owner?.Alive!=true)return false;
        // Original area variants inherit the generic +304 admission. Only the
        // single-recipient variants add a missing-life/mana check. Area runes
        // are still used and consumed when every eligible recipient is full.
        if(area)return true;
        return CanBenefit(Owner);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(area)
        {
            foreach(UnitLegacy recipient in EligibleTargets().ToArray())
                Restore(recipient);
            return;
        }
        Restore(Owner);
    }

    IEnumerable<UnitLegacy> EligibleTargets()
    {
        if(Owner?.World==null)return Array.Empty<UnitLegacy>();
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        return RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,radius).Where(unit=>unit.Alive&&!unit.Removed
                &&Vec2.Dist(Owner.Pos,unit.Pos)<=radius
                &&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true))
            .OrderBy(unit=>unit.SimulationId);
    }

    bool CanBenefit(UnitLegacy unit)=>unit?.Alive==true
        &&(LifeRestored>0&&unit.Life<unit.MaxLife
            ||ManaRestored>0&&unit.Mana<unit.MaxMana);

    void Restore(UnitLegacy unit)
    {
        if(unit?.Alive!=true)return;
        if(LifeRestored>0)unit.Heal(LifeRestored);
        if(ManaRestored>0)
            unit.Mana=MathF.Min(unit.MaxMana,unit.Mana+ManaRestored);
        foreach(string art in TargetArts)
            SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);
    }

    float ReadRestoreField(string field,int level)
    {
        int pointer=char.ToUpperInvariant(field[^1])-'A'+1;
        if(ObjectData is War3TypeData data
            &&data.LevelFields.TryGetValue(new War3ObjectFieldKey(
                    "Data",level,pointer),out string modified)
            &&RuntimeConfigCache.TryReadFloat(modified,out float mapValue))
            return mapValue;
        string value=ObjectData?.GetString($"{field}{level}","");
        return RuntimeConfigCache.ReadFloat(value,0);
    }
}
