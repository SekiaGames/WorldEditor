using System;
using System.Linq;
namespace ET.OpenWC3.Game;

// Game.dll 5256e0/548e20: DataA is a persistent weapon bonus, independent
// of which orb wins. 671a50/543650 select the first eligible inventory slot.


public abstract class RuntimeItemOrbAbility : Ability
{
    float _appliedDamage;
    public float BonusDamage { get; protected set; }
    internal Func<int> InventorySlot { get; set; }
    public int AttackEffectPriority=>0x12+Math.Clamp(InventorySlot?.Invoke()??6,0,6); // 543650.
    protected void RefreshDamageBonus(float value)
    {
        value=MathF.Truncate(value); // 052f30 -> integer weapon accumulator.
        BonusDamage=value;
        if(Owner?.Abilities.Contains(this)==true)
        {
            Owner.DamageBonus+=value-_appliedDamage;
            _appliedDamage=value;
        }
    }
    public override void OnAdd()
    {
        _appliedDamage=BonusDamage;
        Owner.DamageBonus+=_appliedDamage;
    }
    public override void OnRemove()
    {
        Owner.DamageBonus-=_appliedDamage;
        _appliedDamage=0;
    }
    bool Eligible(UnitLegacy target)=>!IsRuntimeLocked&&target?.Alive==true
        &&CheckConfiguredTarget(target);
    public static RuntimeItemOrbAbility Select(UnitLegacy owner,UnitLegacy target)
    {
        RuntimeItemOrbAbility selected=null;int priority=int.MaxValue;
        foreach(var ability in owner.Abilities.Items)
            if(ability is RuntimeItemOrbAbility orb&&orb.Eligible(target))
            {
                int slot=orb.InventorySlot?.Invoke()??6;
                if(selected==null||slot<priority){selected=orb;priority=slot;}
            }
        return selected;
    }
    public bool EnablesWeaponTargetFor(Weapon weapon,UnitLegacy target)=>
        Owner?.IsHero==true&&weapon.Present&&weapon.WeaponType==WeaponType.Melee
        &&target?.Alive==true&&(target.TargetType&TargetFlags.Air)!=0
        &&target.CanBeTargetedBy(Owner,weapon.Targets|TargetFlags.Air)
        &&Eligible(target);
    public bool TryGetAttackMissileFor(Weapon weapon,UnitLegacy target,
        out AttackMissileProfile profile)
    {
        profile=default;
        if(!weapon.Present||(!weapon.IsRanged&&!EnablesWeaponTargetFor(weapon,target))
            ||Select(Owner,target)!=this)return false;
        profile=new AttackMissileProfile(MissileArt,
            MissileSpeed>0?MissileSpeed:weapon.MissileSpeed>0?weapon.MissileSpeed:900f,MissileArc);
        return true;
    }
    public void PrepareAttack(UnitLegacy target)=>PrepareAttack(target,default);
    public void PrepareAttack(UnitLegacy target,Weapon weapon)
    {
        if(Owner.IsIllusion||Select(Owner,target)!=this)return;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        // Retain the selected item effects when inventory changes in flight.
        var poison=Owner.Abilities.Items.OfType<RuntimePoisonAttackAbility>()
            .Where(a=>SourceItem!=null&&ReferenceEquals(a.SourceItem,SourceItem)).ToArray();
        execution.Orb=true;
        execution.OrbAbility=this;
        execution.OrbPoisonAbilities=poison;
        return;
    }
    public void ApplyOrbHitTo(UnitLegacy target,float dealt)=>ApplyOrbHit(Owner,target,dealt);
    protected abstract void ApplyOrbHit(UnitLegacy source,UnitLegacy target,float dealt);
}
