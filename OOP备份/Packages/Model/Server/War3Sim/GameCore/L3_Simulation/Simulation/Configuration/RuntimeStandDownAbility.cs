using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>4ae3f0 unloads this owner's cargo with flag 1; 587350 resumes harvest after release.</summary>


public sealed class RuntimeStandDownAbility : Ability
{
    public RuntimeStandDownAbility() { _isPassiveOverride = false; }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override void OnAdd()=>OrderId="standdown";
    public override bool CheckCastOrder(int id)=>id is 0 or 852113;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)
    {
        if(IsDisabled||Owner?.Alive!=true||target!=null)return false;
        UnitCargoHoldData hold=Owner.CargoHold.Entity;
        return hold!=null&&hold.Passengers.Count>0;
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)=>StandDownAbilitySystem.OnEffect(this,target,point);

}

/// <summary>Abtl calls nearby eligible workers into the owner's existing cargo hold.</summary>


public sealed class RuntimeBattleStationsAbility : Ability
{
    public RuntimeBattleStationsAbility() { _isPassiveOverride = false; }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool CheckCastOrder(int id)=>id is 0 or 852099;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>!IsDisabled&&Owner?.Alive==true
        &&target==null&&Owner.CargoHold.Entity is {} hold&&UnitCargoHoldOps.UsedCargo(hold)<hold.Capacity;
    // 4a1c60: Abtl accepts only its configured unit type, excluding illusions
    // and summoned units before shared cargo capacity/admission is evaluated.
    public bool CanEnter(UnitLegacy unit)=>unit!=null
        &&unit.TypeId==GetLevelString("UnitID",fallback:"opeo")
        &&!unit.IsIllusion&&!unit.Is(Classification.Summoned);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>BattleStationsAbilitySystem.OnEffect(this,target,point);

}
