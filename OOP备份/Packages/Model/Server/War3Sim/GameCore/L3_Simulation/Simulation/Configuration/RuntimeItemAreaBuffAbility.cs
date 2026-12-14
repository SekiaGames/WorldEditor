using System;
using System.Linq;
namespace ET.OpenWC3.Game;

public enum RuntimeItemAreaBuffKind { Armor,MoveSpeed }

/// <summary>Stock no-target area scroll templates AIda and AIsa.</summary>

public sealed class RuntimeItemAreaBuffAbility(
    War3ObjectData objects,RuntimeItemAreaBuffKind kind):Ability
{
    internal War3ObjectData Objects=>objects;
    internal RuntimeItemAreaBuffKind Kind=>kind;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float Amount=>GetLevelFloat("DataA",0,0);
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string BuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>ItemAreaBuffAbilitySystem.OnEffect(this,target,point);

}


public sealed class RuntimeItemAreaBuff(
    RuntimeItemAreaBuffKind kind,float amount):Buff
{
    internal float Amount=>amount;
    public RuntimeItemAreaBuffKind Kind=>kind;
    public override string Name=>ObjectData?.GetString("Bufftip",Rawcode)??Rawcode;
    protected override void OnBuffAdd()=>ItemAreaBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>ItemAreaBuffSystem.OnBuffRemove(this);
}
