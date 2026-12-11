﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Ghost（Aeth）：按 DataA/DataB 忽略单位和建筑碰撞。</summary>


public sealed class RuntimeGhostAbility : Ability
{
        bool _unitCollisionApplied;
    bool _buildingCollisionApplied;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool DoesNotBlockUnits { get; private set; }
    public bool DoesNotBlockBuildings { get; private set; }

    public void RefreshGhostData()
    {
        int level=Math.Max(1,Level);
        DoesNotBlockUnits=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,1)!=0;
        DoesNotBlockBuildings=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataB",level,1)!=0;
        RefreshStates();
    }
    public override void OnAdd()=>RefreshStates();
    public override void OnSpawn()=>RefreshStates();
    public override void OnLevelUp()=>RefreshGhostData();
    public override void OnLevelDown()=>RefreshGhostData();

    public override void OnRemove()
    {
        if(Owner==null)return;
        if(_unitCollisionApplied)
            Owner.RemoveState(StateModType.DisableUnitCollision);
        if(_buildingCollisionApplied)
            Owner.RemoveState(StateModType.DisableBuildingCollision);
        _unitCollisionApplied=false;
        _buildingCollisionApplied=false;
    }

    void RefreshStates()
    {
        if(Owner==null)return;
        SetState(StateModType.DisableUnitCollision,
            Level>0&&DoesNotBlockUnits,ref _unitCollisionApplied);
        SetState(StateModType.DisableBuildingCollision,
            Level>0&&DoesNotBlockBuildings,ref _buildingCollisionApplied);
    }

    void SetState(StateModType state,bool enabled,ref bool applied)
    {
        if(enabled==applied)return;
        if(enabled)Owner.AddState(state);
        else Owner.RemoveState(state);
        applied=enabled;
    }
}
