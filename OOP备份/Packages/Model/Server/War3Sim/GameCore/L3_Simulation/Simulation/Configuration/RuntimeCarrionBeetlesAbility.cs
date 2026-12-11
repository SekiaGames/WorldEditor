using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityCarrionScarabs: two summon groups from one corpse, with a caster cap.</summary>


public sealed class RuntimeCarrionBeetlesAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool SupportsAutoCast=>true;
    public int SummonCount { get; private set; }
    public int SecondarySummonCount { get; private set; }
    public int MaximumBeetles { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";
    public string SecondaryUnitRawcode { get; private set; }="";
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public float TechDurationBonus { get; set; }
    public float CorpseSearchRadius=>Math.Max(0,ConfiguredAreaOfEffect);
    public int ActiveBeetleCount
    {
        get
        {
            var units=Owner?.World?.Units;
            if(units==null)return 0;
            int count=0;
            for(int i=0;i<units.Count;i++)if(IsOwnedBeetle(units[i]))count++;
            return count;
        }
    }

    public void RefreshCarrionBeetlesData()
    {
        int level=Math.Max(1,Level);
        SummonCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        SecondarySummonCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,0));
        SummonedUnitRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"DataC",level);
        SecondaryUnitRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"DataD",level);
        MaximumBeetles=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataE",level,0));
        NormalDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0);
        HeroDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,0);
    }
    public override void OnLevelUp()=>RefreshCarrionBeetlesData();
    public override void OnLevelDown()=>RefreshCarrionBeetlesData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&ActiveBeetleCount+SummonCount+SecondarySummonCount<=MaximumBeetles&&FindCorpse()!=null;
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {target=null;point=Owner?.Pos??default;return Owner?.Alive==true&&CheckCanUse(null,point);}
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        UnitLegacy corpse=FindCorpse();if(corpse==null)return;
        float duration=corpse.UsesHeroSpellRules?HeroDuration:
            ET.StandalonePathing.Core.NativeSoftFloat.Add(NormalDuration,TechDurationBonus);
        SpawnGroup(SummonedUnitRawcode,SummonCount,corpse.Pos,duration);
        SpawnGroup(SecondaryUnitRawcode,SecondarySummonCount,corpse.Pos,duration);
        // 530cb0 consumes exactly one corpse after both loops, even when allocation fails.
        Owner.World.RemoveUnitSilent(corpse);
        int excess=ActiveBeetleCount-MaximumBeetles;
        if(excess>0)
            foreach(var beetle in OwnedBeetles().OrderBy(BeetleRank)
                .ThenByDescending(u=>(u.Pos-Owner.Pos).LengthSquared).ThenBy(u=>u.SimulationId)
                .Take(excess).ToArray())beetle.Death.Die(null,allowBounty:false);
    }
    void SpawnGroup(string id,int count,Vec2 position,float duration)
    {
        if(id.Length<4||objects?.Get(id[..4])==null)return;
        for(int i=0;i<count;i++)
            RuntimeAbilityFactory.SpawnSummoned(objects,Owner,id,position,0,initialize:unit=>
            {
                var marker=new RuntimeCarrionBeetleBuff(duration){Caster=Owner,SourceAbility=this};
                var data=objects?.GetBuff("BUcb");
                if(data!=null)marker.BindBuffObjectData("BUcb",data,Math.Max(1,Level),Owner,this);
                marker.Duration=duration;marker.Permanent=duration<=0;unit.AddAbility(marker);
            });
    }
    int BeetleRank(UnitLegacy unit)
    {
        for(int level=3;level>=1;level--)
            if(unit.TypeId==RuntimeAbilityNumbers.ReadString(ObjectData,"DataC",level)
                ||unit.TypeId==RuntimeAbilityNumbers.ReadString(ObjectData,"DataD",level))return level-1;
        return 0;
    }
    bool IsOwnedBeetle(UnitLegacy unit)
    {
        if(!unit.Alive||unit.Removed)return false;
        var abilities=unit.Abilities.Items;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i] is RuntimeCarrionBeetleBuff marker&&ReferenceEquals(marker.Caster,Owner))return true;
        return false;
    }
    IEnumerable<UnitLegacy> OwnedBeetles()
    {
        var units=Owner?.World?.Units;
        if(units==null)yield break;
        for(int i=0;i<units.Count;i++)if(IsOwnedBeetle(units[i]))yield return units[i];
    }
    public override void OnRemove()
    {
        // 523370 -> 541000/541080 sets each source-linked scarab's life to zero.
        // Same +124 life setter as KillUnit: the summoner is not a damage killer.
        foreach(var beetle in OwnedBeetles().ToArray())beetle.Death.Die(null,allowBounty:false);
        base.OnRemove();
    }
    public UnitLegacy FindCorpse()
    {
        if(Owner?.World==null)return null;
        using var snapshot=RuntimeSpatialUnitQuery.RentAround(Owner.World,Owner.Pos,CorpseSearchRadius);
        UnitLegacy best=null;float bestDistance=0;
        foreach(UnitLegacy unit in snapshot.Units)
        {
            if(!RuntimeMeatCargoAbility.Accessible(unit,Owner)||unit.IsHero||unit.IsBuilding
                ||!(Vec2.Dist(Owner.Pos,unit.Pos)<=CorpseSearchRadius))continue;
            float distance=(Owner.Pos-unit.Pos).LengthSquared;
            int order=distance.CompareTo(bestDistance);
            if(best==null||order<0||(order==0&&unit.SimulationId<best.SimulationId))
            {best=unit;bestDistance=distance;}
        }
        return best;
    }
}

/// <summary>BUcb carries the caster reference used by the global scarab count.</summary>


public sealed class RuntimeCarrionBeetleBuff : Buff
{
    float _duration;
    public RuntimeCarrionBeetleBuff(float duration) {_magic=false;  _duration=duration; _spellStealable=false; TimedLife=true; }

    public override string Name=>"Carrion Scarab";
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd()
    {Owner.TimedLifeBuffRawcode="BUcb";Owner.TimedLifeRemaining=_duration>0?_duration:-1;
        War3UnitBridge.ApplyTimedLife(Owner,"BUcb",_duration>0?_duration:-1,0);}
    public override void OnAdd(){OnBuffAdd();RefreshExpiration();}
    public override void OnSpawn()=>RefreshExpiration();
    protected override void OnBuffRemove()
    {
        if(Owner.TimedLifeBuffRawcode!="BUcb")return;
        War3UnitBridge.RemoveTimedLife(Owner);
        Owner.TimedLifeBuffRawcode="";Owner.TimedLifeRemaining=-1;
    }
    public override void OnTick(float dt) { }
}
