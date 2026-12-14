using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Frost Nova（AUfn）：主目标伤害叠加范围伤害并刷新冰霜减速 Buff。</summary>

public sealed class RuntimeFrostNovaAbility : Ability
{
    internal War3ObjectData Objects=>objects;
    readonly War3ObjectData objects;
    public RuntimeFrostNovaAbility(War3ObjectData objects) { this.objects = objects;  }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float AreaDamage=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float TargetDamage=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Organic|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    public int NextComputerReactionTick;

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        Owner?.World!=null&&target?.Alive==true&&!target.Removed
        &&target.World==Owner.World&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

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
