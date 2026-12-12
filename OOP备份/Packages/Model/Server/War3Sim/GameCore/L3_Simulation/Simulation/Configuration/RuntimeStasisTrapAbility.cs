﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

// Game.dll 4ef520 creates one ward; 4fad40 binds activation/detection/effect
// radii and normal/hero stun durations. DataA is activation time, not count.


public sealed class RuntimeStasisTrapAbility(War3ObjectData objects) : Ability
{
    public int NextReactionTick;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public float ActivationDelay=>Read("DataA");
    public float DetectionRadius=>Read("DataB");
    public float StunRadius=>Read("DataC");
    public float StunDuration=>Read("DataD");
    public float HeroStunDuration=>Read("HeroDur");
    public float WardDuration=>Read("Dur");
    float Read(string field)=>Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,field,Math.Max(1,Level),0));
    static float WardFacing(World world)
    {
        int degrees=(int)(world?.GameplayConfig??War3GameplayConfig.Default).BuildingAngle;
        degrees=ET.StandalonePathing.Placement.PathTexPlacement.QuantizeBuildingAngle(degrees);
        return degrees*MathF.PI/180;
    }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        string unitId=RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",Math.Max(1,Level));
        if(unitId.Length!=4||objects.Get(unitId)==null)return;
        UnitLegacy ward=RuntimeAbilityFactory.SpawnSummoned(objects,Owner,unitId,point,WardDuration,null,
            WardFacing(Owner.World),null,true,false,null,null,null);
        ward.AddAbility(new RuntimeStasisTrapTrigger(objects,this,ActivationDelay,
            DetectionRadius,StunRadius,StunDuration,HeroStunDuration));
    }

    // 5f20b0: combat alarm only. At least five nearby enemies, or the caster
    // itself is under attack at <=50% life. Preflight precedes the 0.5s retry.
}



public sealed class RuntimeStasisTrapTrigger : Ability
{
    readonly War3ObjectData _objects;
    readonly Ability _source;
    readonly float _activation,_detection,_radius,_normalDuration,_heroDuration;
    readonly TargetFlags _targets;
    readonly string _buff;
    int _armedTick,_detonateTick=-1;
    bool _finished,_invisible;
    internal int ArmedTick { get => _armedTick; set => _armedTick = value; }
    internal int DetonateTick { get => _detonateTick; set => _detonateTick = value; }
    internal bool Finished { get => _finished; set => _finished = value; }
    internal bool Invisible { get => _invisible; set => _invisible = value; }
    internal Ability Source => _source;
    internal float Detection => _detection;
    internal float Radius => _radius;
    internal float NormalDuration => _normalDuration;
    internal float HeroDuration => _heroDuration;
    internal string StunBuff => _buff;
    internal War3ObjectData Objects => _objects;
    public override string Name=>"Stasis Trap Trigger";
    public override bool IsPassive=>true;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public RuntimeStasisTrapTrigger(War3ObjectData objects,Ability source,float activation,
        float detection,float radius,float normalDuration,float heroDuration)
    {
        _objects=objects;_source=source;_activation=activation;_detection=detection;
        _radius=radius;_normalDuration=normalDuration;_heroDuration=heroDuration;
        _targets=source.HasConfiguredTargets?source.ConfiguredTargets:
            TargetFlags.Ground|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        // 507cd0/511f10 uses BPSE (pause); authored Bsta belongs to the ward.
        _buff="BPSE";
    }
    public override void OnAdd()=>_armedTick=Owner.World.Tick+(int)MathF.Ceiling(_activation/World.TickSeconds);
    internal bool Eligible(UnitLegacy unit)=>unit!=Owner&&unit.Alive&&!unit.Removed&&!unit.Hidden
        &&!unit.MagicImmune&&!unit.Invulnerable&&unit.CanBeTargetedBy(Owner,_targets,useHeroSpellRules:true);
    internal void RemoveInvisibility()
    {
        if(!_invisible)return;
        Owner.RemoveState(StateModType.Invisible);_invisible=false;
    }
    public override void OnDeath(){RemoveInvisibility();base.OnDeath();}
    public override void OnRemove()=>RemoveInvisibility();
}
