﻿using System;
using ET.OpenWC3.Pathing;
using NativeAttack=ET.StandalonePathing.Abilities.CAbilityAttack;

namespace ET.OpenWC3.Game;



public sealed class RuntimeRootAbility : Ability

{
    readonly War3ObjectData _objects;
    public RuntimeRootAbility(War3ObjectData objects) { _objects = objects; _isPassiveOverride = false; }
    public bool Rooted=>Owner?.IsBuilding==true;
    public bool Transitioning { get; set; }
    public bool ProductionDisabled=>!Rooted||Transitioning;
    public override AbilityTargetMode TargetMode=>Rooted?AbilityTargetMode.None:AbilityTargetMode.Point;
    public override int ResolveCastOrderId(int requested)=>requested==0?(Rooted?852166:852165):requested;
    public override bool CheckCastOrder(int orderId)=>orderId==852166&&Rooted||orderId==852165&&!Rooted;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>target==null&&Owner?.Alive==true&&!Owner.Removed
        &&!IsDisabled&&!Transitioning&&!Owner.State.Paused&&!Owner.Stunned&&!Owner.State.Sleeping;
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>target==null&&Owner?.Alive==true&&!Owner.Removed
        &&!IsDisabled&&!Owner.State.Paused&&!Owner.Stunned&&!Owner.State.Sleeping;
    // 3fe5d0 -> 419230 initializes Root in its rooted form even when
    // UnitAddAbility attaches it to a mobile unit (custom TD heroes do this).
    public override void OnAdd(){SetForm(true);ApplyRootAngle();}
    public override void OnSpawn()=>ApplyRootAngle();
    // 419230 -> 03d5c0 reads the current map's RootAngle into logical facing.
    // NativeFacingPresentation continues the visual turn independently.
    void ApplyRootAngle()=>Owner.Transform.SetFacing(NativeAttack.RootAngle40f760(
        Owner.World?.GameplayConfigOrNull?.RootAngle??War3GameplayConfig.Default.RootAngle));
    public void ApplyWeapons(bool rooted)
    {
        int mask=GetLevelInt(rooted?"DataA":"DataB");
        // These fields select enabled attacks (Aro2: rooted attack 2,
        // uprooted attack 1), while RootDisabled stores the inverse.
        for(int index=0;index<Owner.WeaponList.Count;index++)
        {
            ref Weapon weapon=ref Owner.WeaponAt(index);
            if(weapon.Slot is 1 or 2)weapon.RootDisabled=(mask&(1<<(weapon.Slot-1)))==0;
        }
    }
    public void SetForm(bool rooted,Vec2? point=null)
    {
        var data=_objects.Get(Owner.TypeId);
        MovementType move=data?.GetString("movetp","")?.ToLowerInvariant() switch
        {"horse"=>MovementType.Horse,"hover"=>MovementType.Hover,"amph"=>MovementType.Amphibious,_=>MovementType.Foot};
        MovementType movement=rooted?MovementType.Disabled:move;
        // Native 419230 and 41bb50 -> 3db390 switch movement state without
        // rewriting mover+70. Keep JASS/runtime per-unit speed overrides;
        // MovementType.Disabled already suppresses movement while rooted.
        float speed=Owner.MoveSpeedBase;
        if(Owner.World is {} world)world.SetUnitBuildingState(Owner,rooted,movement,speed,point);
        else
        {
            // Factory abilities bind before the unit is spawned.
            Owner.IsBuilding=rooted;Owner.MovementType=movement;Owner.MoveSpeedBase=speed;
            if(point.HasValue)Owner.Transform.Pos=point.Value;
        }
        if(rooted)Owner.AnimationProperties.Add("alternate");else Owner.AnimationProperties.Remove("alternate");
        Owner.DefenseType=rooted?ParseDefense(data?.GetString("defType","")??"")
            :(DefenseType)Math.Clamp(GetLevelInt("DataD"),0,7);
        ApplyWeapons(rooted);
    }
    static DefenseType ParseDefense(string value)=>value.ToLowerInvariant() switch
    {"small"=>DefenseType.Small,"medium"=>DefenseType.Medium,"large"=>DefenseType.Large,
        "hero"=>DefenseType.Hero,"divine"=>DefenseType.Divine,"none"=>DefenseType.None,"normal"=>DefenseType.Unarmored,_=>DefenseType.Fort};
    public override void OnDeath(){Transitioning=false;ApplyWeapons(Rooted);base.OnDeath();}




}

public sealed class RootOrder : COrder
{
    internal readonly RuntimeRootAbility ability;
    internal readonly RuntimeRootAbility host;
    internal readonly Vec2 point;
    internal readonly int orderId;
    internal readonly MovementExecution _approach;
    internal bool _moving;
    internal bool _begun;
    internal bool _finished;
    internal float _remaining;

    public RootOrder(RuntimeRootAbility ability, RuntimeRootAbility host, Vec2 point, int orderId)
    {
        this.ability = ability;
        this.host = host;
        this.point = point;
        this.orderId = orderId;
        _approach = new(point);
    }

    internal bool Root => orderId == 852165;
    public override bool Interruptable => !_begun;
    public override string WorkAnimation => _begun ? "Morph" : null;
}
