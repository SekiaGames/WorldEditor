using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Drain（AHdr）：按 DataC 间隔抽取生命/法力。敌对目标把实际抽取量交给
/// 施法者；DataD/DataE 是对友军反向输送时的速率。
/// 原生模板的九个 Buff 依次覆盖施法者、目标和奖励生命/法力的表现组合。
/// </summary>


public sealed class RuntimeDrainAbility : Ability
{
    readonly War3ObjectData objects;
    internal War3ObjectData Objects=>objects;
    // CAbilityDrain's native order getter is 852487 (drain).
    public RuntimeDrainAbility(War3ObjectData objects)
    {this.objects=objects;OrderId="drain";}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float HitPointsDrained=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float ManaPointsDrained=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float DrainInterval=>Math.Max(World.TickSeconds,GetLevelFloat("DataC",0,1));
    public float LifeTransferred=>Math.Max(0,GetLevelFloat("DataD",0,0));
    public float ManaTransferred=>Math.Max(0,GetLevelFloat("DataE",0,0));
    public float BonusLifeFactor=>Math.Max(0,GetLevelFloat("DataF",0,0));
    public float BonusLifeDecay=>Math.Max(0,GetLevelFloat("DataG",0,0));
    public float BonusManaFactor=>Math.Max(0,GetLevelFloat("DataH",0,0));
    public float BonusManaDecay=>Math.Max(0,GetLevelFloat("DataI",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public float MaximumRange=>Math.Max(CastRange,ConfiguredAreaOfEffect);
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Organic|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    internal UnitDrainChannel Channel()
    {
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        return unit?.GetComponent<UnitDrainChannel>() ?? unit?.AddComponent<UnitDrainChannel>();
    }

    public override float ExpectedChannelDuration
    {
        get { UnitDrainChannel c = Channel(); return c != null && c.Remaining > 0 ? c.Remaining : NormalDuration; }
    }

    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>DrainAbilitySystem.CheckCanTarget(this,target,point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>DrainAbilitySystem.OnEffect(this,target,point);

    internal void DrainOnce()=>DrainAbilitySystem.DrainOnce(this);

    internal ObjectDataBuff CreateVisualBuff(UnitLegacy owner,string rawcode)
    {
        if(string.IsNullOrWhiteSpace(rawcode))return null;
        ObjectDataBuff buff=objects?.CreateBuff(rawcode,Math.Max(1,Level),
            Owner,this,(Channel()?.Remaining??0)+World.TickSeconds);
        return buff;
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
        =>DrainAbilitySystem.OnCastFinished(this);

    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        DrainAbilitySystem.RemoveRuntimeBuffs(this);
        base.OnRemove();
    }

    internal void RemoveRuntimeBuffs()=>DrainAbilitySystem.RemoveRuntimeBuffs(this);
}


public sealed class RuntimeDrainBonusBuff(
    float lifeDecayPerSecond,float manaDecayPerSecond) : Buff
{
    internal float LifeBonus => DrainBonusBuffSystem.LifeBonus(this);
    internal float ManaBonus => DrainBonusBuffSystem.ManaBonus(this);
    internal float LifeDecayPerSecond => lifeDecayPerSecond;
    internal float ManaDecayPerSecond => manaDecayPerSecond;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Drain Bonus")??"Drain Bonus";

    protected override void OnBuffAdd() { }

    public void AddLifeBonus(float amount)=>DrainBonusBuffSystem.AddLifeBonus(this,amount);

    public void AddManaBonus(float amount)=>DrainBonusBuffSystem.AddManaBonus(this,amount);

    protected override void OnBuffRemove()=>DrainBonusBuffSystem.OnBuffRemove(this);

    internal void DecayLife(float amount)=>DrainBonusBuffSystem.DecayLife(this,amount);

    internal void DecayMana(float amount)=>DrainBonusBuffSystem.DecayMana(this,amount);
}
