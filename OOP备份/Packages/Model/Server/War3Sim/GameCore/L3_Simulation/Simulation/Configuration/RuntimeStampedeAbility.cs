using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityStampede（ANst/Arsp）：DataA 是每秒生成量，持续到 Dur 结束。
/// 五条不重复横向带的移动野兽，碰撞后按 DataE 延迟在 DataD 范围爆炸。
/// </summary>


public sealed class RuntimeStampedeAbility : Ability
{
    TargetFlags _allowedTargets;
    internal TargetFlags AllowedTargets=>_allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>Duration;
    public int MissileCount { get; private set; }
    public float BeastsPerSecond { get; private set; }
    public float MissileCollisionRadius { get; private set; }
    public float DamagePerMissile { get; private set; }
    public float CollisionRadius { get; private set; }
    public float DamageInterval { get; private set; }
    public float Duration { get; private set; }

    public void RefreshStampedeData()
    {
        int level=Math.Max(1,Level);
        BeastsPerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MissileCount=(int)BeastsPerSecond;
        MissileCollisionRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        DamagePerMissile=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        CollisionRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        DamageInterval=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Enemy
                |TargetFlags.Alive|TargetFlags.Vulnerable;
        else
        {
            if((_allowedTargets&TargetRules.Relations)==0)
                _allowedTargets|=TargetFlags.Enemy;
            if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
                _allowedTargets|=TargetFlags.Alive;
            if((_allowedTargets&(TargetFlags.Vulnerable
                    |TargetFlags.Invulnerable))==0)
                _allowedTargets|=TargetFlags.Vulnerable;
        }
    }
    public override void OnLevelUp()=>RefreshStampedeData();
    public override void OnLevelDown()=>RefreshStampedeData();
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
