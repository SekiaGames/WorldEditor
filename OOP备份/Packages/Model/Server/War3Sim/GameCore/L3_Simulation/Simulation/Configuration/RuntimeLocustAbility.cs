﻿namespace ET.OpenWC3.Game;

/// <summary>Locust（Aloc）：从选择、目标与碰撞/寻路系统移除单位。</summary>


public sealed class RuntimeLocustAbility : Ability
{
    bool _applied;
    bool _previousUntargetable;
    bool _previousPathing;

    public override string Name=>ObjectData?.GetString("Name","Locust")??"Locust";
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    public override void OnAdd()=>Apply();
    public override void OnSpawn()=>Apply();

    public override void OnRemove()
    {
        if(!_applied||Owner==null)return;
        Owner.Untargetable=_previousUntargetable;
        if(Owner.World!=null)Owner.World.SetUnitPathing(Owner,_previousPathing);
        else Owner.PathingEnabled=_previousPathing;
        _applied=false;
    }

    void Apply()
    {
        if(_applied||Owner==null)return;
        _previousUntargetable=Owner.Untargetable;
        _previousPathing=Owner.PathingEnabled;
        Owner.Untargetable=true;
        if(Owner.World!=null)Owner.World.SetUnitPathing(Owner,false);
        else Owner.PathingEnabled=false;
        _applied=true;
    }
}
