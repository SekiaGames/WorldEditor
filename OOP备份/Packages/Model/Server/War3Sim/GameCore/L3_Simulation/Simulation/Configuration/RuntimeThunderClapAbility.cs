using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Thunder Clap（AHtc）：范围魔法伤害及移动/攻击速度减益。</summary>


public sealed class RuntimeThunderClapAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float Damage=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float MoveSpeedReduction=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public float AttackSpeedReduction=>Math.Max(0,GetLevelFloat("DataD",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string SlowBuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if(targets==TargetFlags.None)targets=TargetFlags.Ground|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        return TargetRules.ForEnemyArea(targets); } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public bool CanAffect(UnitLegacy target)
    {
        if(Owner==null||target?.Alive!=true||target.Removed
            ||!target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
            ||Vec2.Dist(Owner.Pos,target.Pos)>ConfiguredAreaOfEffect)return false;
        // 6547C0 -> +20C=400420 tests the FIRST required hero level,
        // not the learned rank or the number of ranks. Damage immunity is
        // still independently handled by the receiving damage pipeline.
        return NativeSpellTargetRules.Matches(this,target,"AHtc");
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ThunderClapAbilitySystem.OnEffect(this,target,point);

}


public sealed class RuntimeThunderClapBuff : Buff
{
    public RuntimeThunderClapBuff(
    float moveSpeedReduction,float attackSpeedReduction)
    {
        InitialMoveSpeedReduction=moveSpeedReduction;
        InitialAttackSpeedReduction=attackSpeedReduction;
        _positive=false;
        _spellStealable=false;
    }

    public float InitialMoveSpeedReduction { get; }
    public float InitialAttackSpeedReduction { get; }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Thunder Clap")??"Thunder Clap";

    public void Refresh(float duration,float moveReduction,float attackReduction)=>
        ThunderClapBuffSystem.Refresh(this,duration,moveReduction,attackReduction);

    protected override void OnBuffAdd()=>ThunderClapBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>ThunderClapBuffSystem.OnBuffRemove(this);

    internal void RefreshThunderClapExpiration()=>RefreshExpiration();
}
