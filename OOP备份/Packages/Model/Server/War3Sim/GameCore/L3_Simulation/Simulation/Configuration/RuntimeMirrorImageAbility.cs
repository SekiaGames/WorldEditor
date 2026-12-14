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
    public int ImageCount=>Math.Clamp(GetLevelInt("DataA",0,0),0,9);
    public float DamageDealtFactor=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float DamageReceivedFactor=>Math.Max(0,GetLevelFloat("DataC",0,1));
    public float AnimationDelay=>Math.Max(0,GetLevelFloat("DataD",0,0));
    public float PlacementRadius=>Math.Max(0,GetLevelFloat("Rng",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string IllusionBuffRawcode=>RuntimeIllusionModifierBuff.ReadBuffRawcode(ObjectData,Math.Max(1,Level));
    public override bool TickRunsWhilePaused=>MirrorImageSystem.CreationPending(this);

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

