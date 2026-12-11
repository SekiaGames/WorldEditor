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
    List<UnitLegacy> Children{get=>Ensure()?.Children;}
    HashSet<UnitLegacy> Returning{get=>Ensure()?.Returning;}
    int _nextSpawnTick;
    public override string Name=>"口袋工厂生产";
    public override bool IsPassive=>true;
    public int ProducedCount { get; private set; }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    int IntervalTicks=>Math.Max(1,(int)MathF.Ceiling(interval/World.TickSeconds));
    public override void OnAdd()=>_nextSpawnTick=Owner.World.Tick+IntervalTicks;
    public override void OnTick(float dt)
    {
        if(Owner?.World==null||!Owner.Alive||Owner.Removed)return;
        for(int i=Children.Count-1;i>=0;i--)
        {
            var unit=Children[i];
            if(!unit.Alive||unit.Removed){Children.RemoveAt(i);Returning.Remove(unit);continue;}
            if(leashRange>0&&Vec2.Dist(unit.Pos,Owner.Pos)>leashRange)
            {
                if(Returning.Add(unit))unit.ForceIssue(new COrderTarget(Owner.Pos,851986));
            }
            else Returning.Remove(unit);
        }
        if(Owner.World.Tick<_nextSpawnTick)return;
        _nextSpawnTick=Owner.World.Tick+IntervalTicks;
        // 5888B7 -> 650CB0 must find a producer exit before registration,
        // lifetime installation or summon notification; failed pulses are lost.
        var child=RuntimeAbilityFactory.SpawnSummoned(objects,Owner,unitId,Owner.Pos,duration,ownerPlayerId:null,ownerTeam:0,preparePlacement:unit=>
            {
                var map=Owner.World.PathingMap;
                if(map==null)return true;
                if(!map.TryResolveProducedUnitPlacement(unit,Owner,out var position))return false;
                unit.Transform.Pos=position;
                return true;
            });
        if(child!=null)
        {
            Children.Add(child);ProducedCount++;
            // CBuffFactory d01c3 (5889ce) dispatches the factory's current
            // rally records after the child and its life Buff are installed.
            if(child.CanMove&&Owner.RallyPoint is Vec2 rally)
            {
                COrderTarget order;
                if(Owner.RallyWidget is UnitLegacy target&&target.Alive&&!target.Removed
                    &&!target.Hidden&&NativeOrderTargetVisibility.CanSee(Owner,target))
                    order=ET.OpenWC3.Pathing.CAbilityMove.CreateSmartTarget(target,isRallyMove:true);
                else order=new COrderTarget(rally,851986){IsRallyMove=true};
                child.ForceIssue(order);
            }
        }
    }
    public override void OnRemove(){Children.Clear();Returning.Clear();}
}
