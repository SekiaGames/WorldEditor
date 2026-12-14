using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>ANvc: channelled destructable volcano and independent artillery shots.</summary>


public sealed class RuntimeVolcanoAbility(War3ObjectData objects) : Ability
{
    EntityRef<War3Volcano> _volcano;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>WaveCount*WaveInterval;
    public int RingCount=>GetLevelInt("DataA",0,0);
    public int WaveCount=>Math.Max(0,GetLevelInt("DataB",0,0));
    public float WaveInterval=>Math.Max(World.TickSeconds,GetLevelFloat("DataC",0,0));
    public float Damage=>GetLevelFloat("DataE",0,0);
    public float BuildingFactor=>GetLevelFloat("DataD",0,1);
    public float PartialFactor=>GetLevelFloat("DataF",0,0);
    public int CompletedWaves=>_volcano.Entity?.Waves??0;
    public War3Volcano Volcano=>_volcano.Entity;
    internal EntityRef<War3Volcano> VolcanoRef{get=>_volcano;set=>_volcano=value;}
    internal War3ObjectData Objects=>objects;
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>VolcanoAbilitySystem.OnEffect(this,target,point);

    protected override void OnCastFinished(bool interrupted,bool successful){if(_volcano.Entity!=null)War3VolcanoOps.Stop(_volcano.Entity);}
    public override void OnRemove(){if(IsCasting)CancelCast();base.OnRemove();}
}

public sealed class RuntimeVolcanoHitBuff : Buff
{
    public RuntimeVolcanoHitBuff() { _positive=false; }
    public override string Name=>"火山波次标记";
    public float Damage;
    public void Refresh(float duration){Duration=duration;OnAdd();}
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd(){}
    protected override void OnBuffRemove(){}
}
