namespace ET.OpenWC3.Game;

/// <summary>CAbilityBanish（AHbn）：目标进入虚无并受到 DataA 移速减益。</summary>


public sealed class RuntimeBanishAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>BanishAbilitySystem.CheckCanTarget(this,target,point);

    public override void OnEffect(UnitLegacy target,Vec2 point)
        =>BanishAbilitySystem.Apply(this,target,point,objects);
}


public sealed class RuntimeBanishBuff : Buff
{
    public RuntimeBanishBuff(float moveSpeedReduction,float attackSpeedReduction)
    {
        InitialMoveSpeedReduction=moveSpeedReduction;
        InitialAttackSpeedReduction=attackSpeedReduction;
        _spellStealable=false;
    }

    internal float InitialMoveSpeedReduction { get; }
    internal float InitialAttackSpeedReduction { get; }
    public bool CanAutoDispelByCaster(UnitLegacy caster)=>caster?.World!=null&&Owner!=null
        &&(caster.World.SharedSpellsQuery(caster,Owner)&&!Positive
            ||caster.World.AreEnemies(caster,Owner)&&Positive);
    public override bool Positive=>BanishBuffSystem.IsPositive(this);
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Banish")??"Banish";
    public float AttackSpeedReduction=>BanishBuffSystem.AttackSpeedReduction(this);

    public void Refresh(float duration,float moveReduction,float attackReduction,UnitLegacy caster,Ability source)
        =>BanishBuffSystem.Refresh(this,duration,moveReduction,attackReduction,caster,source);

    protected override void OnBuffAdd()=>BanishBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>BanishBuffSystem.OnBuffRemove(this);

    internal void RefreshBanishExpiration()=>RefreshExpiration();
}
