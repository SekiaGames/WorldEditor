using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityMirrorImage（AOmi）：DataA 创建数量，DataB/DataC 分别为幻象
/// 出伤/承伤倍率，DataD 为创建延迟。
/// </summary>


public sealed class RuntimeMirrorImageAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int ImageCount { get; private set; }
    public float DamageDealtFactor { get; private set; }
    public float DamageReceivedFactor { get; private set; }
    public float AnimationDelay { get; private set; }
    public float PlacementRadius { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string IllusionBuffRawcode { get; private set; }="";
    public override bool TickRunsWhilePaused=>MirrorImageSystem.CreationPending(this);

    public void RefreshMirrorImageData()
    {
        int level=Math.Max(1,Level);
        ImageCount=Math.Clamp(RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0),0,9);
        DamageDealtFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        DamageReceivedFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,1));
        AnimationDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        PlacementRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Rng",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        IllusionBuffRawcode=RuntimeIllusionModifierBuff.ReadBuffRawcode(ObjectData,level);
    }

    public override void OnLevelUp()=>RefreshMirrorImageData();
    public override void OnLevelDown()=>RefreshMirrorImageData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        MirrorImageSystem.Begin(this);
    public override void OnRemove()=>MirrorImageSystem.Clear(this);
    public override void OnDeath(){base.OnDeath();MirrorImageSystem.Clear(this);}

    internal static Vec2 FormationOffset(int index,int slots,float radius,float facing)
    {
        // 61e800 -> 8826f0 -> 4df530: (sin(a), cos(a)), then owner yaw.
        float angle=MathF.PI*2*index/slots;
        float x=MathF.Sin(angle)*radius,y=MathF.Cos(angle)*radius;
        return new Vec2(x*MathF.Cos(facing)-y*MathF.Sin(facing),
            x*MathF.Sin(facing)+y*MathF.Cos(facing));
    }

}

