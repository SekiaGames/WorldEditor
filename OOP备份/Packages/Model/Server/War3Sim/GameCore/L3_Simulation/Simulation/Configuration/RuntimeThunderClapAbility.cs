using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Thunder Clap（AHtc）：范围魔法伤害及移动/攻击速度减益。</summary>


public sealed class RuntimeThunderClapAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    TargetFlags _allowedTargets;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float Damage { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SlowBuffRawcode { get; private set; }="";

    public void RefreshThunderClapData()
    {
        int level=Math.Max(1,Level);
        Damage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        SlowBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(SlowBuffRawcode.Length>4)SlowBuffRawcode=SlowBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Enemy
                |TargetFlags.Alive|TargetFlags.Vulnerable;
        _allowedTargets=TargetRules.ForEnemyArea(_allowedTargets);
    }

    public override void OnLevelUp()=>RefreshThunderClapData();
    public override void OnLevelDown()=>RefreshThunderClapData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public bool CanAffect(UnitLegacy target)
    {
        if(Owner==null||target?.Alive!=true||target.Removed
            ||!target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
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
