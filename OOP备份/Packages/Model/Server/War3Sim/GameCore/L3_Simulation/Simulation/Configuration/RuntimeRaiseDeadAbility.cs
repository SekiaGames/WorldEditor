﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityRaiseDead / CAbilityItemRaiseDead (Arai/AIrd): consumes one nearby
/// ordinary corpse and creates the configured summons at that corpse. Game.dll
/// does not apply an owner/alliance test to the corpse query.
/// </summary>


public sealed class RuntimeRaiseDeadAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool SupportsAutoCast=>ObjectData?.GetString("code",ObjectData.BaseId)
        .Equals("Arai",StringComparison.OrdinalIgnoreCase)==true;
    public int SummonCount { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";
    public int SecondarySummonCount { get; private set; }
    public string SecondaryUnitRawcode { get; private set; }="";
    public float SummonedUnitDuration { get; private set; }
    public float TechDurationBonus { get; set; }
    public float CorpseSearchRadius { get; private set; }

    public void RefreshRaiseDeadData()
    {
        int level=Math.Max(1,Level);
        SummonCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,1));
        SummonedUnitRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"DataC",level);
        if(SummonedUnitRawcode.Length<4)SummonedUnitRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(SummonedUnitRawcode.Length>4)
            SummonedUnitRawcode=SummonedUnitRawcode[..4];
        SecondarySummonCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,0));
        SecondaryUnitRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"DataD",level);
        if(SecondaryUnitRawcode.Length>4)SecondaryUnitRawcode=SecondaryUnitRawcode[..4];
        SummonedUnitDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        CorpseSearchRadius=ConfiguredAreaOfEffect>0
            ?ConfiguredAreaOfEffect
            :float.IsFinite(CastRange)&&CastRange>0?CastRange:900f;
    }

    public override void OnLevelUp()=>RefreshRaiseDeadData();
    public override void OnLevelDown()=>RefreshRaiseDeadData();

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target==null&&FindCorpse()!=null;
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {target=null;point=default;return SupportsAutoCast&&Owner?.Alive==true&&CheckCanUse(null,Owner.Pos);}

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        UnitLegacy corpse=FindCorpse();
        if(corpse==null)return;
        int spawned=0;
        for(int index=0;index<SummonCount&&SummonedUnitRawcode.Length==4;index++)
            if(RuntimeAbilityFactory.SpawnSummoned(objects,Owner,
                SummonedUnitRawcode,corpse.Pos,Math.Max(0,SummonedUnitDuration+TechDurationBonus))!=null)
                spawned++;
        for(int index=0;index<SecondarySummonCount&&SecondaryUnitRawcode.Length==4;index++)
            if(RuntimeAbilityFactory.SpawnSummoned(objects,Owner,
                SecondaryUnitRawcode,corpse.Pos,Math.Max(0,SummonedUnitDuration+TechDurationBonus))!=null)spawned++;
        if(spawned>0)Owner.World.RemoveUnitSilent(corpse);
    }

    public UnitLegacy FindCorpse()
    {
        if(Owner?.World==null)return null;
        return RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,CorpseSearchRadius)
            .Where(unit=>RuntimeMeatCargoAbility.Accessible(unit,Owner)&&!unit.IsHero
                &&!unit.IsBuilding
                &&Vec2.Dist(Owner.Pos,unit.Pos)<=CorpseSearchRadius)
            .OrderBy(unit=>Vec2.Dist(Owner.Pos,unit.Pos))
            .ThenBy(unit=>unit.SimulationId)
            .FirstOrDefault();
    }
}
