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
    float _duration;
    public RuntimeCarrionBeetleBuff(float duration) {_magic=false;  _duration=duration; _spellStealable=false; TimedLife=true; }

    public override string Name=>"Carrion Scarab";
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd()
    {Owner.TimedLifeBuffRawcode="BUcb";Owner.TimedLifeRemaining=_duration>0?_duration:-1;
        War3UnitBridge.ApplyTimedLife(Owner,"BUcb",_duration>0?_duration:-1,0);}
    public override void OnAdd(){OnBuffAdd();RefreshExpiration();}
    public override void OnSpawn()=>RefreshExpiration();
    protected override void OnBuffRemove()
    {
        if(Owner.TimedLifeBuffRawcode!="BUcb")return;
        War3UnitBridge.RemoveTimedLife(Owner);
        Owner.TimedLifeBuffRawcode="";Owner.TimedLifeRemaining=-1;
    }
}
