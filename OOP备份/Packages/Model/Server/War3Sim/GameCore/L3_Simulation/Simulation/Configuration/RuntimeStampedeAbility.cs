using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityStampede（ANst/Arsp）：DataA 是每秒生成量，持续到 Dur 结束。
/// 五条不重复横向带的移动野兽，碰撞后按 DataE 延迟在 DataD 范围爆炸。
/// </summary>


public sealed class RuntimeStampedeAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>Duration;
    public int MissileCount=>(int)BeastsPerSecond;
    public float BeastsPerSecond=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float MissileCollisionRadius=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float DamagePerMissile=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public float CollisionRadius=>Math.Max(0,GetLevelFloat("DataD",0,0));
    public float DamageInterval=>Math.Max(0,GetLevelFloat("DataE",0,0));
    public float Duration=>Math.Max(0,GetLevelFloat("Dur",0,0));

    internal TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if(targets==TargetFlags.None)
                return TargetFlags.Ground|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
            if((targets&TargetRules.Relations)==0)targets|=TargetFlags.Enemy;
            if((targets&(TargetFlags.Alive|TargetFlags.Dead))==0)targets|=TargetFlags.Alive;
            if((targets&(TargetFlags.Vulnerable|TargetFlags.Invulnerable))==0)
                targets|=TargetFlags.Vulnerable;
            return targets;
        }
    }
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        StampedeSystem.Begin(this,point);

    protected override void OnCastFinished(bool interrupted,bool successful)=>
        StampedeSystem.Finish(this);
    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        base.OnRemove();
    }
}
