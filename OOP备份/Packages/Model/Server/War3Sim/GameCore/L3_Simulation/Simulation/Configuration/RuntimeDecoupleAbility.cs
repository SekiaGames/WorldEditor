﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Adec creates both configured units and retires the coupled unit.</summary>


public sealed class RuntimeDecoupleAbility(War3ObjectData objects,Func<War3ObjectData,string,int,Vec2,float,UnitLegacy> spawn) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override int ResolveCastOrderId(int requested)=>requested==0?0xd021d:requested;
    public override bool CheckCastOrder(int orderId)=>orderId==0xd021d;
    string UnitId(string field)=>RuntimeAbilityNumbers.ReadString(ObjectData,field,Math.Max(1,Level)).Trim();
    bool CanSplit()=>!IsDisabled&&Level>0&&Owner?.Alive==true&&!Owner.Removed&&Owner.World!=null
        &&objects.Get(UnitId("DataA"))!=null&&objects.Get(UnitId("DataB"))!=null;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>base.CheckCanUse(target,point)&&CanSplit();
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CanSplit())return;
        var world=Owner.World;float ratio=Owner.Life/Math.Max(1,Owner.MaxLife);
        // Construct both before changing authoritative state. Game.dll 49f4b0
        // distributes the source life ratio, with a minimum of one HP each.
        UnitLegacy first=spawn(objects,UnitId("DataA"),Owner.Team,Owner.Pos,Owner.Facing);
        UnitLegacy second=spawn(objects,UnitId("DataB"),Owner.Team,Owner.Pos,Owner.Facing);
        Owner.World?.BindCreatedUnit(first);
        Owner.World?.BindCreatedUnit(second);
        first.PlayerId=second.PlayerId=Owner.PlayerId;
        world.RemoveUnitSilent(Owner);world.Spawn(first);world.Spawn(second);
        world.Publish(new War3UnitTypeChanged { Unit = first });world.Publish(new War3UnitTypeChanged { Unit = second });
        first.Life=Math.Max(1,ratio*first.MaxLife);second.Life=Math.Max(1,ratio*second.MaxLife);
        world.SetUnitPosition(first,first.Pos);world.SetUnitPosition(second,second.Pos);
        foreach(UnitLegacy unit in new[]{first,second})
            foreach(Ability ability in unit.Abilities)
                if(ability.ObjectData?.GetString("code",ability.ObjectData.BaseId)=="Acoi")
                    ability.CdRemaining=ability.Cooldown;
    }
}
