namespace ET.OpenWC3.Game;

/// <summary>CAbilityEntanglingRoots（AEer）：定身并每秒造成 DataA 魔法伤害。</summary>


public sealed class RuntimeEntanglingRootsAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DamagePerSecond=>EntanglingRootsAbilitySystem.DamagePerSecond(this);
    public float NormalDuration=>EntanglingRootsAbilitySystem.NormalDuration(this);
    public float HeroDuration=>EntanglingRootsAbilitySystem.HeroDuration(this);
    public float TechDurationBonus
    {
        get => EntanglingRootsAbilitySystem.TechDurationBonus(this);
        set => EntanglingRootsAbilitySystem.SetTechDurationBonus(this,value);
    }
    public string RootsBuffRawcode=>EntanglingRootsAbilitySystem.BuffRawcode(this);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        EntanglingRootsAbilitySystem.CheckCanTarget(this,target,point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        EntanglingRootsAbilitySystem.Apply(this,target,point,objects);
}



public sealed class RuntimeEntanglingRootsBuff : Buff
{
    public RuntimeEntanglingRootsBuff(float damagePerSecond) { InitialDamagePerSecond=damagePerSecond; _positive = false; }
    public override bool BlocksWebAutoCast=>true;
    internal float InitialDamagePerSecond { get; }
    public float DamagePerSecond=>EntanglingRootsBuffSystem.DamagePerSecond(this);
    public override string Name=>ObjectData?.GetString("Bufftip","Entangling Roots")
        ??"Entangling Roots";
    protected override void OnBuffAdd()=>EntanglingRootsBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>EntanglingRootsBuffSystem.OnBuffRemove(this);
}
