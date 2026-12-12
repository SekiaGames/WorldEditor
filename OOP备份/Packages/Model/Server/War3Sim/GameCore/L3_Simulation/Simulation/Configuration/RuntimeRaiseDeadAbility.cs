using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityRaiseDead / CAbilityItemRaiseDead (Arai/AIrd): consumes one nearby
/// ordinary corpse and creates the configured summons at that corpse. Game.dll
/// does not apply an owner/alliance test to the corpse query.
/// </summary>


public sealed class RuntimeRaiseDeadAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool SupportsAutoCast=>ObjectData?.GetString("code",ObjectData.BaseId)
        .Equals("Arai",StringComparison.OrdinalIgnoreCase)==true;
    public int SummonCount=>RaiseDeadSystem.SummonCount(this);
    public string SummonedUnitRawcode=>RaiseDeadSystem.SummonedUnitRawcode(this);
    public int SecondarySummonCount=>RaiseDeadSystem.SecondarySummonCount(this);
    public string SecondaryUnitRawcode=>RaiseDeadSystem.SecondaryUnitRawcode(this);
    public float SummonedUnitDuration=>RaiseDeadSystem.SummonedUnitDuration(this);
    public float TechDurationBonus
    {
        get => RaiseDeadSystem.TechDurationBonus(this);
        set => RaiseDeadSystem.SetTechDurationBonus(this, value);
    }
    public float CorpseSearchRadius=>RaiseDeadSystem.CorpseSearchRadius(this);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        RaiseDeadSystem.CheckCanTarget(this,target,point);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)=>
        RaiseDeadSystem.TryAcquireAutoCastTarget(this,out target,out point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>RaiseDeadSystem.Apply(this,objects);

    public UnitLegacy FindCorpse()=>RaiseDeadSystem.FindCorpse(this);
}
