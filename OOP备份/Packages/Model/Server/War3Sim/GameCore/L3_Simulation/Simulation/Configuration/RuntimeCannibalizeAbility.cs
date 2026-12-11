﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Acan/Acn2: immediate corpse search followed by a healing channel.</summary>


public sealed class RuntimeCannibalizeAbility : Ability
{
    float _remaining;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override float ExpectedChannelDuration=>ConsumptionDuration;
    public override bool RepeatsChannelAnimation=>true;
    public float HealingPerSecond { get; private set; }
    public float CorpseSearchRadius { get; private set; }
    public float ConsumptionDuration { get; private set; }
    public void RefreshCannibalizeData()
    {
        int level=Math.Max(1,Level);
        HealingPerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        CorpseSearchRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        ConsumptionDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
    }
    public override void OnLevelUp()=>RefreshCannibalizeData();
    public override void OnLevelDown()=>RefreshCannibalizeData();
    public UnitLegacy FindCorpse()
    {
        var world=Owner?.World;if(world==null)return null;
        using var query=RuntimeSpatialUnitQuery.RentAround(world,Owner.Pos,CorpseSearchRadius);
        UnitLegacy best=null;float bestDistance=0;int bestId=0;
        foreach(UnitLegacy unit in query.Units)
        {
            if(!RuntimeMeatCargoAbility.Accessible(unit,Owner)||unit.IsHero||unit.IsBuilding
                ||unit.Is(Classification.Mechanical)||!CheckConfiguredTarget(unit)
                ||!(Vec2.Dist(Owner.Pos,unit.Pos)<=CorpseSearchRadius))continue;
            float distance=Vec2.Dist(Owner.Pos,unit.Pos);int id=unit.SimulationId;
            int comparison=distance.CompareTo(bestDistance);
            if(best!=null&&(comparison>0||comparison==0&&id>=bestId))continue;
            best=unit;bestDistance=distance;bestId=id;
        }
        return best;
    }
    public override UnitLegacy ResolveCastApproachTarget(UnitLegacy target,Vec2 point)=>FindCorpse();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&Owner?.Alive==true&&Owner.Life<Owner.MaxLife&&HealingPerSecond>0
        &&ConsumptionDuration>0&&FindCorpse()!=null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        UnitLegacy corpse=FindCorpse();
        if(corpse==null||Owner.DistanceTo(corpse)>CastRange+.01f)return;
        // Claim at the effect point so another eater/raise-dead cast cannot
        // consume the same corpse while this channel is running.
        Owner.World.RemoveUnitSilent(corpse);
        _remaining=ConsumptionDuration;
        Owner.Flags|=UnitFlags.Channeling;
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(Owner?.Alive!=true||Owner.Removed||Owner.Silenced||Owner.Stunned||IsDisabled)
        {FinishChannel(interrupted:true);return;}
        float elapsed=Math.Min(_remaining,Math.Max(0,dt));
        Owner.Heal(HealingPerSecond*elapsed);
        _remaining-=elapsed;
        if(_remaining<=.0001f||Owner.Life>=Owner.MaxLife)FinishChannel(interrupted:false);
    }
    protected override void OnCastFinished(bool interrupted,bool successful)=>_remaining=0;
    public override void OnRemove()
    {if(IsCasting)CancelCast();base.OnRemove();}
}
