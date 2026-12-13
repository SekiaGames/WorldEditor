using System;
using System.Linq;
namespace ET.OpenWC3.Game;

public sealed class RuntimeAcidBombAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MoveReduction => GetLevelFloat("DataA", 0, 0f);
    public float AttackReduction => GetLevelFloat("DataB", 0, 0f);
    public float ArmorReduction => GetLevelFloat("DataC", 0, 0f);
    public float PrimaryDamage => Math.Max(0, GetLevelFloat("DataD", 0, 0f));
    public float SecondaryDamage => Math.Max(0, GetLevelFloat("DataE", 0, 0f));
    public float DamageInterval => Math.Max(World.TickSeconds, GetLevelFloat("DataF", 0, 0f));
    public float NormalDuration => Math.Max(0, GetLevelFloat("Dur", 0, 0f));
    public float HeroDuration => Math.Max(0, GetLevelFloat("HeroDur", 0, NormalDuration));
    public void RefreshAcidBombData()
    {
        int level=Math.Max(1,Level);
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshAcidBombData();
    public override void OnLevelDown()=>RefreshAcidBombData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true
        &&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>AcidBombAbilitySystem.OnEffect(this,target,point);

}

public sealed class RuntimeAcidBombBuff(float moveReduction,float attackReduction,
    float armorReduction,float damage,float interval) : Buff
{
    internal float InitialMoveReduction=>moveReduction;
    internal float InitialAttackReduction=>attackReduction;
    internal float InitialArmorReduction=>armorReduction;
    internal float DamageAmount=>damage;
    internal float DamageInterval=>interval;
    public override string Name=>"酸性炸弹";
    protected override void OnBuffAdd()=>AcidBombBuffSystem.OnBuffAdd(this);
    public override void OnAdd()
    {
        base.OnAdd();
        RefreshExpiration(roundUp:true);
    }
    protected override void OnBuffRemove()=>AcidBombBuffSystem.OnBuffRemove(this);
}
