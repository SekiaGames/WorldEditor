using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityBattleRoar（ANbr）：范围友军获得伤害、护甲和生命回复增益。</summary>


public sealed class RuntimeBattleRoarAbility : Ability
{
    internal War3ObjectData Objects=>objects;
    readonly War3ObjectData objects;
    public RuntimeBattleRoarAbility(War3ObjectData objects) { this.objects = objects;  }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    /// <summary>DataA: **固定**攻击加成点数(10/20/30/40), 非百分比(差异 D-02 已纠错)。</summary>
    public float AttackDamageBonus=>GetLevelFloat("DataA",0,0);
    public float ArmorBonus=>GetLevelFloat("DataB",0,0);
    public float LifeRegeneration=>GetLevelFloat("DataC",0,0);
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string BattleRoarBuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if((targets&TargetRules.Relations)==0)targets|=TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self;
        return targets|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>BattleRoarAbilitySystem.OnEffect(this,target,point);

}


public sealed class RuntimeBattleRoarBuff(
    float attackDamageBonus,float armorBonus,float lifeRegeneration) : Buff
{
    internal float InitialArmorBonus=>armorBonus;
    internal float InitialLifeRegeneration=>lifeRegeneration;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Battle Roar")??"Battle Roar";
    protected override void OnBuffAdd()=>BattleRoarBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>BattleRoarBuffSystem.OnBuffRemove(this);
    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        if(damage.IsAttack)
            damage.BonusAmount+=Math.Max(0,attackDamageBonus);
    }
}
