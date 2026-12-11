using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3;

// 战斗/移动/目标合法性门面方法


public sealed partial class UnitLegacy
{
    // 651900 -> 5dd920 also rejects the mover's immobilization counter.
    internal bool CanPursueCombatTarget => CanMove && !Snared;
    public bool UsesHeroSpellRules
    {
        get
        {
            if(IsHero)return true;
            var abilities=Abilities.Items;
            for(int i=0;i<abilities.Count;i++)
                if(abilities[i].ProvidesResistantSkin)return true;
            return false;
        }
    }

    UnitTurretLookAtState TurretLookAt =>
        EcsUnit.GetComponent<UnitTurretLookAtState>() ?? EcsUnit.AddComponent<UnitTurretLookAtState>();

    internal COrder TurretLookAtOrder
    {
        get => TurretLookAt.Order;
        set => TurretLookAt.Order = value;
    }

    internal UnitLegacy TurretLookAtTarget
    {
        get => TurretLookAt.Target;
        set => TurretLookAt.Target = value;
    }
    // Bug 19: native buildings keep the foundation still and turn only the
    // turret bone ("Bone_Turret" in HumanTower/TowerDefenseTower; the well
    // dragon head comes from the stacked tower) toward the attack target.
    // Route through the SetUnitLookAt channel: FindLookAtNode returns -1 for
    // models without such a node, so this is a no-op elsewhere. Order/target
    // changes clear the owned look-at through OrderQueue. Runs before the
    // NeedsAttackFacing gate because buildings carry no Amov and bail there.


    // Native 651900/6528e0 gates attack facing through Amov. A rooted unit
    // commits logical facing immediately; NativeFacingPresentation still turns
    // the model independently. Moving attackers retain the ordinary turn gate.













}
