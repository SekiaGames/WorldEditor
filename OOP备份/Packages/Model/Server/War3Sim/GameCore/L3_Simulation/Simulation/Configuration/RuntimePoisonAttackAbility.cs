namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityPoisonAttack（Apoi）：命中后施加 DataA 毒伤与 DataB/DataC 双减速。
/// Buff 与技能紧密关联，放在同一文件。
/// </summary>


public sealed class RuntimePoisonAttackAbility(War3ObjectData objects) : Ability
{
    public int AttackEffectPriority=>0x18;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public float DamagePerSecond=>PoisonAttackSystem.DamagePerSecond(this);
    public float MoveSpeedReduction=>PoisonAttackSystem.MoveSpeedReduction(this);
    public float AttackSpeedReduction=>PoisonAttackSystem.AttackSpeedReduction(this);
    public float NormalDuration=>PoisonAttackSystem.NormalDuration(this);
    public float HeroDuration=>PoisonAttackSystem.HeroDuration(this);
    public string PoisonBuffRawcode=>PoisonAttackSystem.BuffRawcode(this);

    public void PrepareAttack(UnitLegacy target)=>
        PoisonAttackSystem.PrepareAttack(this,target,objects);

    public void ApplyPoisonHit(UnitLegacy target,float dealt,UnitLegacy source=null)=>
        PoisonAttackSystem.ApplyPoisonHit(this,target,dealt,source,objects);
}
