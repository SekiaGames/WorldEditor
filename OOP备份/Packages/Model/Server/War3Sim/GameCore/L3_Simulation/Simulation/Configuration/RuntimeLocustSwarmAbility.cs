using System;
using System.Collections.Generic;
using System.Linq;
using ET.OpenWC3.Pathing;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityLocustSwarm: staggered release, stored healing and return.</summary>


public sealed class RuntimeLocustSwarmAbility(War3ObjectData objects) : Ability
{
    int _remainingUnits;
    float _releaseTimer,_swarmRemaining;
    bool _active;
    internal bool SwarmActive => _active;
    internal float SwarmRemaining { get => _swarmRemaining; set => _swarmRemaining = value; }
    internal float ReleaseTimer { get => _releaseTimer; set => _releaseTimer = value; }
    internal int RemainingUnits => _remainingUnits;
    readonly HashSet<RuntimeLocustSwarmAgent> _agents=[];
    UnitLocustSwarm State()=>Owner?.EcsUnit?.GetComponent<UnitLocustSwarm>();
    UnitLocustSwarm Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitLocustSwarm>()??u.AddComponent<UnitLocustSwarm>();}return s;}
    List<UnitLegacy> SpawnedUnits=>Ensure()?.LastSpawned;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int UnitCount { get; private set; }
    public float ReleaseInterval { get; private set; }
    public int MaximumUnitsPerTarget { get; private set; }
    public float DamageReturnFactor { get; private set; }
    public float DamageReturnThreshold { get; private set; }
    public float SwarmDuration { get; private set; }
    public float TechDurationBonus { get; set; }
    public string SwarmUnitRawcode { get; private set; }="";
    public void RefreshLocustSwarmData()
    {
        int level=Math.Max(1,Level);
        UnitCount=Math.Clamp(RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,1),1,40);
        ReleaseInterval=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        MaximumUnitsPerTarget=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,0);
        DamageReturnFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
        DamageReturnThreshold=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0);
        SwarmDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0);
        SwarmUnitRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",level);
        if(SwarmUnitRawcode.Length>4)SwarmUnitRawcode=SwarmUnitRawcode[..4];
    }
    public override void OnLevelUp()=>RefreshLocustSwarmData();
    public override void OnLevelDown()=>RefreshLocustSwarmData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        Recall();SpawnedUnits.Clear();_remainingUnits=UnitCount;
        _releaseTimer=0;_active=true;
        _swarmRemaining=ET.StandalonePathing.Core.NativeSoftFloat.Add(SwarmDuration,TechDurationBonus);
        ReleaseOne();
    }
    internal void ReleaseOne()
    {
        if(Owner?.Alive!=true||Owner.World==null||SwarmUnitRawcode.Length!=4
            ||objects?.Get(SwarmUnitRawcode)==null){_remainingUnits=0;return;}
        // 629ba0 creates at the caster position, then configures Aloc before orders.
        var unit=UnitFactory.Create(objects,SwarmUnitRawcode,Owner.PlayerId,Owner.Pos,0,bind:Owner.World.BindCreatedUnit);
        unit.Team=Owner.Team;unit.PlayerId=Owner.PlayerId;unit.TeamColorIndex=Owner.TeamColorIndex;
        unit.Classifications|=Classification.Summoned;unit.AutoAttack=false;
        var agent=new RuntimeLocustSwarmAgent(this,Owner,DamageReturnFactor,DamageReturnThreshold,
            ConfiguredAreaOfEffect);
        agent.ForgetCallback = Forget;
        _agents.Add(agent);unit.AddAbility(agent);SpawnedUnits.Add(unit);
        _remainingUnits--;_releaseTimer+=ReleaseInterval;
        Owner.World.Spawn(unit);
        EventBus.Fire(Owner.World, new EventContext{Event=GameEvent.UnitSummoned,Source=Owner,
            Target=unit,TriggerUnit=Owner,TriggerPlayerId=Owner.PlayerId,SummoningUnit=Owner,SummonedUnit=unit});
    }
    internal void Recall()
    {
        _active=false;_remainingUnits=0;
        foreach(var agent in _agents.ToArray())agent.Recall();
    }
    internal void Forget(RuntimeLocustSwarmAgent agent)=>_agents.Remove(agent);
    void KillAgents()
    {
        _active=false;_remainingUnits=0;
        foreach(var agent in _agents.ToArray())if(agent.Owner?.Alive==true)agent.Owner.Death.Die(null,allowBounty:false);
    }
    public override void OnDeath(){KillAgents();base.OnDeath();}
    public override void OnRemove(){KillAgents();base.OnRemove();}
}

/// <summary>Aloc swarm controller; 606e00 accumulates damage * DataD in +98.</summary>

public sealed class RuntimeLocustSwarmAgent(RuntimeLocustSwarmAbility source,UnitLegacy caster,
    float factor,float threshold,float area,int? maximumUnitsPerTarget=null) : Ability
{
    internal Action<RuntimeLocustSwarmAgent> ForgetCallback;
    internal float _scan,_retirementRemaining;
    public float StoredHealing
    {
        get => State()?.StoredHealing ?? 0;
        internal set { UnitLocustSwarm state = State(); if (state != null) state.StoredHealing = value; }
    }
    UnitLocustSwarm State()
    {
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        return unit?.GetComponent<UnitLocustSwarm>() ?? unit?.AddComponent<UnitLocustSwarm>();
    }
    public UnitLegacy Target { get; internal set; }
    public bool Returning { get; internal set; }
    public bool Ending { get; internal set; }
    public UnitLegacy Caster=>caster;
    internal float Area=>area;
    public Vec2? PatrolDestination { get; internal set; }
    public static Vec2 NativePatrolPoint(Vec2 center,float radius,float angleFraction,float radialFraction,Vec2 min,Vec2 max)
    {
        float angle=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(angleFraction,6.2831855f);
        float distance=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(radialFraction,radius);
        float x=ET.StandalonePathing.Core.NativeSoftFloat.Add(center.X,
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(distance,ET.StandalonePathing.Execution.TrigTable.NativeSin054150(angle)));
        float y=ET.StandalonePathing.Core.NativeSoftFloat.Add(center.Y,
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(distance,ET.StandalonePathing.Execution.TrigTable.NativeCos054150(angle)));
        return new Vec2(Math.Clamp(x,min.X,max.X),Math.Clamp(y,min.Y,max.Y));
    }
    public int MaximumUnitsPerTarget { get; }=maximumUnitsPerTarget??source.MaximumUnitsPerTarget;
    public int TargetPlayerId { get; internal set; }=-1;
    public string TargetFamily { get; private set; }="Aloc";
    public override string Name=>"Locust swarm controller";
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public override void OnAdd()=>TargetFamily=Owner.Abilities.OfType<RuntimeLocustAbility>().FirstOrDefault()?.Rawcode??"Aloc";
    public int TargetScore(UnitLegacy target)
    {
        if(target==null||Owner?.World==null||MaximumUnitsPerTarget<=0)return 0;
        int occupied=0;
        // 46ff20/5813a0 identify a counter by rawcode and exact player ID.
        // Separate casters owned by one player therefore share the target cap.
        foreach(var unit in Owner.World.Units)
        foreach(var agent in unit.Abilities.OfType<RuntimeLocustSwarmAgent>())
            if(unit.Alive&&!unit.Removed&&agent.Target==target
                &&agent.TargetFamily==TargetFamily&&agent.TargetPlayerId==Owner.PlayerId)occupied++;
        if(occupied>=MaximumUnitsPerTarget)return 0;
        float ratio=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(target.Life,target.MaxLife);
        float missing=ET.StandalonePathing.Core.NativeSoftFloat.Add(1f,-ratio);
        // 623bd0 adds 0x05000000 to a nonzero float's exponent, then truncates.
        int bits=BitConverter.SingleToInt32Bits(missing);
        if((bits&0x7f800000)!=0)bits=unchecked(bits+0x05000000);
        return Math.Max(1,unchecked((int)BitConverter.Int32BitsToSingle(bits)));
    }
    public bool SourceUsable=>caster?.Alive==true&&!caster.Removed&&!caster.Hidden
        &&Owner?.World!=null&&(caster.Pos-Owner.Pos).LengthSquared<=9*area*area;
    // 6260a9 subtracts the threshold from stored healing before the epsilon
    // comparison. Equality (and a near-equal value below it) already returns.
    public bool NeedsReturn=>Math.Abs(ET.StandalonePathing.Core.NativeSoftFloat.Add(StoredHealing,-threshold))<.001f
        ||StoredHealing>threshold;
    public float NativeTargetDistanceSquared(UnitLegacy target)
    {
        float originX=Owner.World?.Terrain?.OriginX??0,originY=Owner.World?.Terrain?.OriginY??0;
        float Cell(float value,float origin)=>ET.StandalonePathing.Sim.CantPathCandidateRange.WorldToCells(
            ET.StandalonePathing.Core.NativeSoftFloat.Add(value,-origin));
        float dx=ET.StandalonePathing.Core.NativeSoftFloat.Add(Cell(target.Pos.X,originX),-Cell(Owner.Pos.X,originX));
        float dy=ET.StandalonePathing.Core.NativeSoftFloat.Add(Cell(target.Pos.Y,originY),-Cell(Owner.Pos.Y,originY));
        return ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dx,dx),
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dy,dy));
    }
    public bool WithinAttackTether(UnitLegacy target)
    {
        if(target==null||Owner==null||caster==null)return false;
        // 47b330 disables the restriction for near-zero or negative radii.
        if(Math.Abs(area)<.001f||area<0)return true;
        float weaponRange=0;
        foreach(var weapon in Owner.WeaponList)
            if(weapon.IsEnabledFor(Owner))weaponRange=Math.Max(weaponRange,weapon.EffectiveRange);
        float range=ET.StandalonePathing.Core.NativeSoftFloat.Add(area,weaponRange);
        float radius=ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathCandidateRange.WorldToCells(range),target.CollisionSize/32f);
        float originX=Owner.World?.Terrain?.OriginX??0,originY=Owner.World?.Terrain?.OriginY??0;
        float Cell(float value,float origin)=>ET.StandalonePathing.Sim.CantPathCandidateRange.WorldToCells(
            ET.StandalonePathing.Core.NativeSoftFloat.Add(value,-origin));
        float dx=ET.StandalonePathing.Core.NativeSoftFloat.Add(Cell(target.Pos.X,originX),-Cell(caster.Pos.X,originX));
        float dy=ET.StandalonePathing.Core.NativeSoftFloat.Add(Cell(target.Pos.Y,originY),-Cell(caster.Pos.Y,originY));
        float square=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(radius,radius);
        float distance=ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dx,dx),
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dy,dy));
        return square>distance||Math.Abs(ET.StandalonePathing.Core.NativeSoftFloat.Add(distance,-square))<.001f;
    }
    internal IEnumerable<UnitLegacy> TetherCandidates()
    {
        // 47b330 explicitly disables the tether for negative/near-zero areas.
        float radius=float.PositiveInfinity;
        if(float.IsFinite(area)&&area>=.001f)
        {
            float weaponRange=0;
            foreach(var weapon in Owner.WeaponList)
                if(weapon.IsEnabledFor(Owner))weaponRange=Math.Max(weaponRange,weapon.EffectiveRange);
            radius=area+weaponRange+Owner.World.MaximumCollisionRadiusForQuery()
                +32f*MathF.Sqrt(.001f);
        }
        return RuntimeSpatialUnitQuery.Around(Owner.World,caster.Pos,radius);
    }
    public float HealingFactor=>factor;
    public void Recall()
    {
        Ending=true;_retirementRemaining=7f;
        if(Owner?.Alive==true&&!Returning)BeginReturn();
    }
    internal void BeginReturn()
    {
        Target=null;PatrolDestination=null;Returning=true;Owner.ForceIssue(new LocustReturnOrder(caster));
    }
    internal void DeliverReturn()
    {
        float stored=StoredHealing;StoredHealing=0;
        if(SourceUsable)
        {
            if(stored>0)caster.Health.Heal(stored);
            else if(stored<0)
            {
                caster.Life=Math.Clamp(ET.StandalonePathing.Core.NativeSoftFloat.Add(caster.Life,stored),0,caster.MaxLife);
                if(caster.Life<=0)caster.Death.Die(null);
            }
        }
        if(Ending){Owner.World.RemoveUnitSilent(Owner);return;}
        Returning=false;_scan=0;
    }
    public override void OnDeath()=>Target=null;
    public override void OnRemove(){Target=null;ForgetCallback?.Invoke(this);}




}
