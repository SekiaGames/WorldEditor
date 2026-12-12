using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;



public sealed class RuntimePocketFactoryAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public float SpawnInterval { get; private set; }
    public string SpawnUnitId { get; private set; }="";
    public string FactoryUnitId { get; private set; }="";
    public float SpawnDuration { get; private set; }
    public float SpawnOffset { get; private set; }
    public float LeashRange { get; private set; }
    public float FactoryDuration { get; private set; }
    public void RefreshPocketFactoryData()
    {
        int level=Math.Max(1,Level);
        SpawnInterval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        SpawnUnitId=RuntimeAbilityNumbers.ReadString(ObjectData,"DataB",level);
        FactoryUnitId=RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",level);
        SpawnDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0));
        SpawnOffset=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0));
        LeashRange=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0));
        FactoryDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
    }
    public override void OnLevelUp()=>RefreshPocketFactoryData();
    public override void OnLevelDown()=>RefreshPocketFactoryData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        // 56de00 launches CMissileSummonFactory; only its 56b520 arrival
        // creates the unit and installs the factory production effect.
        var delivery=new Delivery(objects,Owner,Owner.PlayerId,Owner.Team,
            FactoryUnitId,FactoryDuration,SpawnUnitId,SpawnInterval,SpawnDuration,
            SpawnOffset,LeashRange,point);
        War3PocketFactoryMissileOps.Create(Owner.World,Owner.Pos,point,
            MissileArt,MissileSpeed>0?MissileSpeed:1000,MissileArc,Owner.Team,
            delivery.Arrive);
    }


struct Delivery(War3ObjectData objects,UnitLegacy source,int player,int team,
        string factoryId,float factoryDuration,string childId,float interval,
        float childDuration,float offset,float leash,Vec2 point)
    {
        public void Arrive(World world)
        {
            if(source.World!=world)return;
            var factory=RuntimeAbilityFactory.SpawnSummoned(objects,source,factoryId,point,factoryDuration,ownerPlayerId:player,ownerTeam:team,preparePlacement:null);
            if(factory==null)return;
            factory.AddAbility(new RuntimePocketFactoryProduction(objects,childId,
                interval,childDuration,offset,leash));
        }
    }
}


public sealed class RuntimePocketFactoryProduction(War3ObjectData objects,string unitId,
    float interval,float duration,float offset,float leashRange) : Ability
{
    UnitPocketFactory State()=>Owner?.EcsUnit?.GetComponent<UnitPocketFactory>();
    UnitPocketFactory Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitPocketFactory>()??u.AddComponent<UnitPocketFactory>();}return s;}
    internal List<UnitLegacy> Children{get=>Ensure()?.Children;}
    internal HashSet<UnitLegacy> Returning{get=>Ensure()?.Returning;}
    int _nextSpawnTick;
    internal int NextSpawnTick { get => _nextSpawnTick; set => _nextSpawnTick = value; }
    internal int SpawnIntervalTicks => IntervalTicks;
    internal string SpawnUnitId => unitId;
    internal float SpawnDuration => duration;
    internal float SpawnLeashRange => leashRange;
    internal War3ObjectData Objects => objects;
    public override string Name=>"口袋工厂生产";
    public override bool IsPassive=>true;
    public int ProducedCount { get; internal set; }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    int IntervalTicks=>Math.Max(1,(int)MathF.Ceiling(interval/World.TickSeconds));
    public override void OnAdd()=>_nextSpawnTick=Owner.World.Tick+IntervalTicks;
    public override void OnRemove(){Children.Clear();Returning.Clear();}
}
