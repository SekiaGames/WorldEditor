using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// Immolation（AEim）：切换、激活耗蓝、按 DataB 每秒费率和 Dur 周期扣蓝并对合法目标应用
/// DataA 伤害与 BuffID。零伤害模板仍维持开关和 Buff，供 DotA JASS 消费。
/// </summary>


public sealed class RuntimeImmolationAbility : Ability
{
    readonly War3ObjectData _objects;
    internal War3ObjectData Objects=>_objects;

    public RuntimeImmolationAbility(War3ObjectData objects)=>_objects=objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active=>ImmolationSystem.Active(this);
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:Active?852178:852177;
    public override bool CheckCastOrder(int order)=>order==852177&&!Active||order==852178&&Active;
    public float DamagePerInterval=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float ManaDrainedPerSecond=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float ManaDrainedPerInterval=>ManaDrainedPerSecond*Interval;
    public float BufferManaRequired=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public float Interval=>Math.Max(World.TickSeconds,GetLevelFloat("Dur",0,1));
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if((targets&TargetRules.Shapes)==0)targets|=TargetFlags.Ground|TargetFlags.Air;
        if((targets&TargetRules.Relations)==0)targets|=TargetFlags.Enemy;
        return targets; } }

    public override void OnLevelDown()
    {
        if(Level<=0)Deactivate();
    }

    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)
    {
        if(Active)
        {
            Deactivate();
            return false;
        }
        // This step pays Cost. Command admission (+370) checks Cost+DataC
        // earlier; direct trigger/queue calls are a separate entry path.
        if(Level<=0||IsDisabled||Owner?.Alive!=true||Owner.Silenced
            ||Owner.Mana<ManaCost)return false;
        Owner.Mana-=ManaCost;
        ImmolationSystem.Activate(this);
        return false;
    }


    public override void OnDeath()
    {
        Deactivate();
        base.OnDeath();
    }

    public override void OnRemove()=>Deactivate();

    public void Deactivate()=>ImmolationSystem.Deactivate(this);
}
