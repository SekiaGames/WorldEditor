namespace ET.OpenWC3.Game;

/// <summary>CAbilityCarrionScarabs: two summon groups from one corpse, with a caster cap.</summary>


public sealed class RuntimeCarrionBeetlesAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool SupportsAutoCast=>true;
    public int SummonCount=>CarrionBeetlesSystem.SummonCount(this);
    public int SecondarySummonCount=>CarrionBeetlesSystem.SecondarySummonCount(this);
    public int MaximumBeetles=>CarrionBeetlesSystem.MaximumBeetles(this);
    public string SummonedUnitRawcode=>CarrionBeetlesSystem.SummonedUnitRawcode(this);
    public string SecondaryUnitRawcode=>CarrionBeetlesSystem.SecondaryUnitRawcode(this);
    public float NormalDuration=>CarrionBeetlesSystem.NormalDuration(this);
    public float HeroDuration=>CarrionBeetlesSystem.HeroDuration(this);
    public float TechDurationBonus
    {
        get => CarrionBeetlesSystem.TechDurationBonus(this);
        set => CarrionBeetlesSystem.SetTechDurationBonus(this, value);
    }
    public float CorpseSearchRadius=>CarrionBeetlesSystem.CorpseSearchRadius(this);
    public int ActiveBeetleCount=>CarrionBeetlesSystem.ActiveBeetleCount(this);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        CarrionBeetlesSystem.CheckCanTarget(this,target,point);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)=>
        CarrionBeetlesSystem.TryAcquireAutoCastTarget(this,out target,out point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        CarrionBeetlesSystem.Apply(this,objects);

    public override void OnRemove()
    {
        CarrionBeetlesSystem.OnRemove(this);
        base.OnRemove();
    }

    public UnitLegacy FindCorpse()=>CarrionBeetlesSystem.FindCorpse(this);
}

/// <summary>BUcb carries the caster reference used by the global scarab count.</summary>


public sealed class RuntimeCarrionBeetleBuff : Buff
{
    readonly float initialDuration;
    public RuntimeCarrionBeetleBuff(float duration) {_magic=false;initialDuration=duration;_spellStealable=false;TimedLife=true;}

    internal float InitialDuration=>initialDuration;
    public override string Name=>"Carrion Scarab";
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd()=>CarrionBeetleBuffSystem.OnBuffAdd(this);
    public override void OnAdd()=>CarrionBeetleBuffSystem.OnAdd(this);
    public override void OnSpawn()=>CarrionBeetleBuffSystem.OnSpawn(this);
    protected override void OnBuffRemove()=>CarrionBeetleBuffSystem.OnBuffRemove(this);
    internal void RefreshCarrionBeetleExpiration()=>RefreshExpiration();
}
