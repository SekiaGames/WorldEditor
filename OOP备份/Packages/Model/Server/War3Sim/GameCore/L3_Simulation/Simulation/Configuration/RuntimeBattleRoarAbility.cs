using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityBattleRoar（ANbr）：范围友军获得伤害、护甲和生命回复增益。</summary>


public sealed class RuntimeBattleRoarAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeBattleRoarAbility(War3ObjectData objects) { this.objects = objects;  }
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    /// <summary>DataA: **固定**攻击加成点数(10/20/30/40), 非百分比(差异 D-02 已纠错)。</summary>
    public float AttackDamageBonus { get; private set; }
    public float ArmorBonus { get; private set; }
    public float LifeRegeneration { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string BattleRoarBuffRawcode { get; private set; }="";

    public void RefreshBattleRoarData()
    {
        int level=Math.Max(1,Level);
        // DataA=10/20/30/40 是固定攻击点数, **不除 100**(D-02)。
        AttackDamageBonus=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0);
        ArmorBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        LifeRegeneration=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        BattleRoarBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(BattleRoarBuffRawcode.Length>4)
            BattleRoarBuffRawcode=BattleRoarBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshBattleRoarData();
    public override void OnLevelDown()=>RefreshBattleRoarData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.Around(world,Owner.Pos,radius).Where(unit=>unit.Alive
                    &&!unit.Removed
                    &&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
                    &&Vec2.Dist(Owner.Pos,unit.Pos)<=radius)
                .OrderBy(unit=>unit.SimulationId).ToArray())
        {
            foreach(RuntimeBattleRoarBuff existing in candidate.Abilities
                        .OfType<RuntimeBattleRoarBuff>()
                        .Where(buff=>buff.Rawcode.Equals(BattleRoarBuffRawcode,
                            StringComparison.OrdinalIgnoreCase)).ToArray())
                candidate.RemoveAbility(existing);
            var buff=new RuntimeBattleRoarBuff(AttackDamageBonus,
                ArmorBonus,LifeRegeneration);
            BuffTypeData data=objects?.GetBuff(BattleRoarBuffRawcode);
            if(data!=null)buff.BindBuffObjectData(BattleRoarBuffRawcode,data,
                Math.Max(1,Level),Owner,this);
            else buff.BindObjectData(BattleRoarBuffRawcode,ObjectData,
                Math.Max(1,Level));
            buff.ApplyDuration(NormalDuration,HeroDuration);
            candidate.AddAbility(buff);
        }
    }
}


public sealed class RuntimeBattleRoarBuff(
    float attackDamageBonus,float armorBonus,float lifeRegeneration) : Buff
{
    float _appliedArmor;
    float _appliedRegeneration;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Battle Roar")??"Battle Roar";
    protected override void OnBuffAdd()
    {
        _appliedArmor=armorBonus;
        _appliedRegeneration=lifeRegeneration;
        Owner.ArmorBonus+=_appliedArmor;
        Owner.LifeRegen+=_appliedRegeneration;
    }
    protected override void OnBuffRemove()
    {
        Owner.ArmorBonus-=_appliedArmor;
        Owner.LifeRegen-=_appliedRegeneration;
        _appliedArmor=0;
        _appliedRegeneration=0;
    }
    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        // ★ D-02 口径纠错: Battle Roar 的 DataA=10/20/30/40 是**固定攻击加成**,
        //   不是百分比。此前实现 `DamageMultiplier *= 1 + DataA/100` 把 +10 点
        //   变成 +10% —— 基础攻击 ~20 的单位只吃到 +2 点(差 5 倍), 高攻单位
        //   反而超额。原版走 bonusDamage(固定附加), 这里改用 BonusAmount。
        if(damage.IsAttack)
            damage.BonusAmount+=Math.Max(0,attackDamageBonus);
    }
}
