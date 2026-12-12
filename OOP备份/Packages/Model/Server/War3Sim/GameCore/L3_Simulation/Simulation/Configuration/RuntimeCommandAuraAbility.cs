using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Command Aura（AOac）：DataA 为伤害增量；DataD=0 时按倍率，非零时按固定值。
/// DataB/DataC 分别控制近战/远程武器。
/// </summary>


public class RuntimeCommandAuraAbility : AuraAbility
{
    internal War3ObjectData Objects;
    public RuntimeCommandAuraAbility(War3ObjectData objects) { Objects = objects; }
    internal TargetFlags AllowedTargets;
    public float DamageFactor { get; internal set; }
    public float TechDamageFactorBonus { get; internal set; }
    public bool AffectsMelee { get; internal set; }
    public bool AffectsRanged { get; internal set; }
    public bool FlatBonus { get; internal set; }
    public string AuraBuffRawcode { get; internal set; }="";

    public void SetTechDamageFactorBonus(float bonus)
    {
        TechDamageFactorBonus=bonus;
    }

    public override void OnLevelUp()=>this.RefreshCommandAuraData();
    public override void OnLevelDown()=>this.RefreshCommandAuraData();
    public bool BuffMatches(AuraBuff buff)=>buff is RuntimeCommandAuraBuff command
        &&command.Matches(DamageFactor+TechDamageFactorBonus,AffectsMelee,AffectsRanged,FlatBonus);
    public override bool CanRetainBuff(AuraBuff buff)=>buff?.Owner!=null&&CanAffect(buff.Owner);

    protected override bool CanAffect(UnitLegacy target)
    {
        if(IsDisabled)return false;
        return target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    }

}


public sealed class RuntimeCommandAuraBuff : AuraBuff
{
    readonly float _damageFactor;
    readonly bool _affectsMelee;
    readonly bool _affectsRanged;
    readonly bool _flatBonus;
    public RuntimeCommandAuraBuff(
    float damageFactor,bool affectsMelee,bool affectsRanged,bool flatBonus) : base() { _damageFactor=damageFactor; _affectsMelee=affectsMelee; _affectsRanged=affectsRanged; _flatBonus=flatBonus; _magic=false; }

    public override bool Positive=>_damageFactor>=0;
    public override bool AutoDispel=>false;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Command Aura")??"Command Aura";
    public float DamageFactor=>_damageFactor;
    public bool FlatBonus=>_flatBonus;
    public bool Matches(float factor,bool melee,bool ranged,bool flat)=>
        _damageFactor==factor&&_affectsMelee==melee&&_affectsRanged==ranged&&_flatBonus==flat;


    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }

    public void ApplyOutgoingDamage(ref DamageData d)
    {
        if(!d.IsAttack||(d.IsRanged?!_affectsRanged:!_affectsMelee))return;
        // Game.dll resolves identical aura buffs by strength; two sources of
        // BEar (or another shared BuffID) do not multiply the same attack twice.
        // Different aura BuffIDs remain independently stackable.
        if(!IsDominantCopy())return;
        if(_flatBonus)d.BonusAmount+=_damageFactor;
        else d.DamageMultiplier*=Math.Max(0,1f+_damageFactor);
    }

    bool IsDominantCopy()
    {
        if(Owner==null)return true;
        foreach(RuntimeCommandAuraBuff other in Owner.Abilities
            .OfType<RuntimeCommandAuraBuff>())
        {
            if(ReferenceEquals(other,this)
                ||!string.Equals(other.Rawcode,Rawcode,
                    StringComparison.OrdinalIgnoreCase))continue;
            if(other.DamageFactor>DamageFactor+0.0001f)return false;
            if(Math.Abs(other.DamageFactor-DamageFactor)<=0.0001f
                &&(other.Source?.SimulationId??int.MaxValue)
                    <(Source?.SimulationId??int.MaxValue))return false;
        }
        return true;
    }
}

/// <summary>
/// CAbilityAuraTrueshot（AEar）与 Command Aura 共享 DataA-D 的武器类型/
/// 固定值开关合同；保留独立运行时类型以对应原生 RTTI。
/// </summary>

public sealed class RuntimeTrueshotAuraAbility : RuntimeCommandAuraAbility
{
    public RuntimeTrueshotAuraAbility(War3ObjectData objects) : base(objects) { }
}
