using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Frost Nova（AUfn）：主目标伤害叠加范围伤害并刷新冰霜减速 Buff。</summary>

public sealed class RuntimeFrostNovaAbility : Ability
{
    internal War3ObjectData Objects=>objects;
    readonly War3ObjectData objects;
    public RuntimeFrostNovaAbility(War3ObjectData objects) { this.objects = objects;  }
    internal TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float AreaDamage { get; private set; }
    public float TargetDamage { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;
    public int NextComputerReactionTick;

    public void RefreshFrostNovaData()
    {
        int level=Math.Max(1,Level);
        AreaDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        TargetDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Organic
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshFrostNovaData();
    public override void OnLevelDown()=>RefreshFrostNovaData();
    public override void OnEffect(UnitLegacy target,Vec2 point)=>FrostNovaAbilitySystem.OnEffect(this,target,point);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        Owner?.World!=null&&target?.Alive==true&&!target.Removed
        &&target.World==Owner.World&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

}

public sealed class RuntimeFrostNovaBuff(
    float moveSpeedReduction,float attackSpeedReduction) : Buff
{
    internal float InitialMoveSpeedReduction=>moveSpeedReduction;
    internal float InitialAttackSpeedReduction=>attackSpeedReduction;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Frost Nova")??"Frost Nova";

    public void RefreshFrom(RuntimeFrostNovaAbility source,string rawcode,IRuntimeObjectData data,
        float duration,float move,float attack)=>
        FrostNovaBuffSystem.RefreshFrom(this,source,rawcode,data,duration,move,attack);

    protected override void OnBuffAdd()=>FrostNovaBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>FrostNovaBuffSystem.OnBuffRemove(this);

    internal void RefreshFrostNovaExpiration()=>RefreshExpiration();
}
