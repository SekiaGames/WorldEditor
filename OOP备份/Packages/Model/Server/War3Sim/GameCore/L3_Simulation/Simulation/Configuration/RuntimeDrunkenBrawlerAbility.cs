using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityCritProc（ANdb）：被动暴击与闪避。</summary>


public sealed class RuntimeDrunkenBrawlerAbility : Ability
{
    public int AttackEffectPriority=>0xb;
    public bool StopsAttackEffectSelection=>false; // Shared 4c54e0.
    float _appliedEvasion;
    float _criticalPercent;
    int _procAttempts=1;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float CriticalChance { get; private set; }
    public float CriticalMultiplier { get; private set; }
    public float DataC { get; private set; }
    public float EvasionChance { get; private set; }
    public float DataE { get; private set; }

    public void RefreshDrunkenBrawlerData()
    {
        int level=Math.Max(1,Level);
        _criticalPercent=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        CriticalChance=Math.Clamp(_criticalPercent/100f,0,1);
        CriticalMultiplier=Math.Max(1,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,1));
        DataC=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        EvasionChance=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0),0,1);
        DataE=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0);
        RefreshAppliedEvasion();
    }

    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public override void OnAdd()=>RefreshAppliedEvasion();
    public override void OnSpawn()=>RefreshAppliedEvasion();
    public override void OnLevelUp()=>RefreshDrunkenBrawlerData();
    public override void OnLevelDown()=>RefreshDrunkenBrawlerData();
    public override void OnDisabledStateChanged()=>RefreshAppliedEvasion();
    public override void OnRemove()
    {
        if(Owner==null)return;
        Owner.Health.RemoveEvasionSource(_appliedEvasion);
        _appliedEvasion=0;
    }

    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData damage)
    {
        if(!damage.IsAttack)return;
        if(!TryRoll())return;
        ApplyCritical(ref damage);
        if(target!=null&&!Owner.IsIllusion&&DataC!=0&&target.Alive)ForcePunch(target);
    }
    public void PrepareAttack(UnitLegacy target)=>PrepareAttack(target,Owner.Weapons.SelectWeapon(target));
    public void PrepareAttack(UnitLegacy target,Weapon weapon)
    {
        if(target?.Alive!=true)return;
        bool ranged=weapon.Present&&weapon.WeaponType==WeaponType.Missile
            ||weapon.Present&&Owner.TryGetAttackMissile(weapon,target,out _);
        if(!TryRoll())return;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.CritProc=true;
        execution.CritMultiplier=CriticalMultiplier;
        execution.CritBonus=DataC;
        execution.CritRanged=ranged;
        execution.CritIllusion=Owner.IsIllusion;
        execution.CritCannotMiss=DataE!=0;
        return;
    }
    bool TryRoll()
    {
        // 4C50B0 consumes stream 3 even at zero probability.
        if(Level<=0||IsDisabled||IsRuntimeLocked||Owner?.World==null)return false;
        // 4c50b0 -> 4b8680 shares the native critical coefficient table.
        // Misses increase +84; a proc resets it to one. Availability changes
        // do not reset this attempt state.
        float threshold=CriticalStrikeSystem.NativeProcThreshold(_criticalPercent,_procAttempts);
        if(Owner.World.ScriptRandom.Stream(3).NextUnit()>threshold){_procAttempts++;return false;}
        _procAttempts=1;
        return true;
    }
    void ApplyCritical(ref DamageData damage)
    {
        // 4c54e0 multiplies the ordinary attack first.
        damage.Amount=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(damage.Amount,CriticalMultiplier);
        damage.Crit=true;
        damage.CannotMiss|=DataE!=0;
        damage.CriticalStrikeDisplayAmount=damage.Amount*damage.DamageMultiplier;
        if(damage.IsRanged&&!Owner.IsIllusion)damage.BonusAmount+=DataC;
    }
    void ForcePunch(UnitLegacy target)
    {
        // 4b0460 uses the actual +348=4ab550 mask (1<<17, Force),
        // independently of the main attack's armor/type and critical amount.
        target.TakeDamage(new DamageData{Source=Owner,Amount=DataC,
            AttackType=AttackType.Spells,DamageType=DamageType.Force});
    }

    void RefreshAppliedEvasion()
    {
        if(Owner==null)return;
        Owner.Health.RemoveEvasionSource(_appliedEvasion);
        _appliedEvasion=Level>0&&!IsDisabled&&!IsRuntimeLocked?EvasionChance:0;
        if(_appliedEvasion>0)Owner.Health.AddEvasionSource(_appliedEvasion);
    }
}
