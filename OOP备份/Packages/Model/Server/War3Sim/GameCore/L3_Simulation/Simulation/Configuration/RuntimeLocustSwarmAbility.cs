using System;
using System.Collections.Generic;
using System.Linq;
using ET.OpenWC3.Pathing;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityLocustSwarm: staggered release, stored healing and return.</summary>


public sealed class RuntimeLocustSwarmAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    internal bool SwarmActive=>LocustSwarmSystem.SwarmActive(this);
    internal float SwarmRemaining
    {
        get => LocustSwarmSystem.SwarmRemaining(this);
        set => LocustSwarmSystem.SetSwarmRemaining(this,value);
    }
    internal float ReleaseTimer
    {
        get => LocustSwarmSystem.ReleaseTimer(this);
        set => LocustSwarmSystem.SetReleaseTimer(this,value);
    }
    internal int RemainingUnits=>LocustSwarmSystem.RemainingUnits(this);
    public int UnitCount=>LocustSwarmSystem.UnitCount(this);
    public float ReleaseInterval=>LocustSwarmSystem.ReleaseInterval(this);
    public int MaximumUnitsPerTarget=>LocustSwarmSystem.MaximumUnitsPerTarget(this);
    public float DamageReturnFactor=>LocustSwarmSystem.DamageReturnFactor(this);
    public float DamageReturnThreshold=>LocustSwarmSystem.DamageReturnThreshold(this);
    public float SwarmDuration=>LocustSwarmSystem.SwarmDuration(this);
    public float TechDurationBonus
    {
        get => LocustSwarmSystem.TechDurationBonus(this);
        set => LocustSwarmSystem.SetTechDurationBonus(this,value);
    }
    public string SwarmUnitRawcode=>LocustSwarmSystem.SwarmUnitRawcode(this);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>LocustSwarmSystem.Begin(this,objects);

    public override void OnDeath()
    {LocustSwarmSystem.KillAgents(this);base.OnDeath();}
    public override void OnRemove()
    {LocustSwarmSystem.KillAgents(this);base.OnRemove();}
}

/// <summary>Aloc swarm controller; 606e00 accumulates damage * DataD in +98.</summary>

public sealed class RuntimeLocustSwarmAgent(RuntimeLocustSwarmAbility source,UnitLegacy caster,
    float factor,float threshold,float area,int? maximumUnitsPerTarget=null) : Ability
{
    internal RuntimeLocustSwarmAbility Source=>source;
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
    internal float Scan
    {
        get => State()?.Scan ?? 0;
        set { UnitLocustSwarm state = State(); if (state != null) state.Scan = value; }
    }
    internal float RetirementRemaining
    {
        get => State()?.RetirementRemaining ?? 0;
        set { UnitLocustSwarm state = State(); if (state != null) state.RetirementRemaining = value; }
    }
    public UnitLegacy Target
    {
        get => State()?.Target;
        internal set { UnitLocustSwarm state = State(); if (state != null) state.Target = value; }
    }
    public bool Returning
    {
        get => State()?.Returning == true;
        internal set { UnitLocustSwarm state = State(); if (state != null) state.Returning = value; }
    }
    public bool Ending
    {
        get => State()?.Ending == true;
        internal set { UnitLocustSwarm state = State(); if (state != null) state.Ending = value; }
    }
    public UnitLegacy Caster=>caster;
    internal float Area=>area;
    public Vec2? PatrolDestination
    {
        get => State()?.PatrolDestination;
        internal set { UnitLocustSwarm state = State(); if (state != null) state.PatrolDestination = value; }
    }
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
    public int TargetPlayerId
    {
        get => State()?.TargetPlayerId ?? -1;
        internal set { UnitLocustSwarm state = State(); if (state != null) state.TargetPlayerId = value; }
    }
    public string TargetFamily
    {
        get => State()?.TargetFamily ?? "Aloc";
        private set { UnitLocustSwarm state = State(); if (state != null) state.TargetFamily = value; }
    }
    public override string Name=>"Locust swarm controller";
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public override void OnAdd()=>TargetFamily=Owner.Abilities.OfType<RuntimeLocustAbility>().FirstOrDefault()?.Rawcode??"Aloc";
    public int TargetScore(UnitLegacy target)
    {
        if(target==null||Owner?.World==null||MaximumUnitsPerTarget<=0)return 0;
        int occupied=0;
        foreach(var unit in Owner.World.Units)
        foreach(var agent in unit.Abilities.OfType<RuntimeLocustSwarmAgent>())
            if(unit.Alive&&!unit.Removed&&agent.Target==target
                &&agent.TargetFamily==TargetFamily&&agent.TargetPlayerId==Owner.PlayerId)occupied++;
        if(occupied>=MaximumUnitsPerTarget)return 0;
        float ratio=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(target.Life,target.MaxLife);
        float missing=ET.StandalonePathing.Core.NativeSoftFloat.Add(1f,-ratio);
        int bits=BitConverter.SingleToInt32Bits(missing);
        if((bits&0x7f800000)!=0)bits=unchecked(bits+0x05000000);
        return Math.Max(1,unchecked((int)BitConverter.Int32BitsToSingle(bits)));
    }
    public bool SourceUsable=>caster?.Alive==true&&!caster.Removed&&!caster.Hidden
        &&Owner?.World!=null&&(caster.Pos-Owner.Pos).LengthSquared<=9*area*area;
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
        Ending=true;RetirementRemaining=7f;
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
        Returning=false;Scan=0;
    }
    public override void OnDeath()=>Target=null;
    public override void OnRemove(){Target=null;LocustSwarmAgentSystem.Forget(this);}
}
