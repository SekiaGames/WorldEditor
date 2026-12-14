using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;

/// <summary>Wind Walk（AOwk）：淡入隐身、移动速度、破隐攻击附加伤害和真实 Buff。</summary>


public sealed class RuntimeWindWalkAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override IReadOnlyList<string> RuntimePreloadArts=>WindWalkAbilitySystem.PreloadArts(this,objects);


}


public sealed class RuntimeWindWalkBuff : Buff
{
    readonly float fadeDuration;
    readonly float moveSpeedFactor;
    readonly float backstabDamage;
    readonly string windWalkArt;
    readonly bool cannotMiss;
    public RuntimeWindWalkBuff(float fadeDuration,float moveSpeedFactor,float backstabDamage,
        string windWalkArt=null,bool cannotMiss=false)
    {
        this.fadeDuration=fadeDuration;
        this.moveSpeedFactor=moveSpeedFactor;
        this.backstabDamage=backstabDamage;
        this.windWalkArt=windWalkArt;
        this.cannotMiss=cannotMiss;
        if(!string.IsNullOrWhiteSpace(windWalkArt))_visualModelPath=windWalkArt;
    }
    public int AttackEffectPriority=>0xb;
    public bool StopsAttackEffectSelection=>false;
    public override string Name=>
        ObjectData?.GetString("Bufftip","Wind Walk")??"Wind Walk";
    public float FadeDuration=>fadeDuration;
    public float MoveSpeedFactor=>moveSpeedFactor;
    public float BackstabDamage=>backstabDamage;
    public bool BackstabCannotMiss=>cannotMiss;

    protected override void OnBuffAdd()=>WindWalkBuffSystem.OnAdd(this);

    protected override void OnBuffRemove()=>WindWalkBuffSystem.OnRemove(this);

    public override void OnOwnerActionStarted()=>WindWalkBuffSystem.OnOwnerActionStarted(this);

    public override void OnOwnerAbilityCast(Ability ability)=>WindWalkBuffSystem.OnOwnerAbilityCast(this,ability);

    public void ApplyOutgoingDamage(ref DamageData damage)=>WindWalkBuffSystem.ApplyOutgoingDamage(this,ref damage);

    public void PrepareAttack(UnitLegacy target)=>WindWalkBuffSystem.PrepareAttack(this,target);

    internal void ArmBackstabCleanup()
    {
        Duration=.01f;
        Permanent=false;
        RefreshExpiration(roundUp:true);
    }
}
