using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Command Aura（AOac）：DataA 为伤害增量；DataD=0 时按倍率，非零时按固定值。
/// DataB/DataC 分别控制近战/远程武器。
/// </summary>


public class RuntimeCommandAuraAbility : AuraAbility
{
    public override float Radius=>Math.Max(0,GetLevelFloat("Area",0,ConfiguredAreaOfEffect));
    internal override TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive|TargetFlags.Vulnerable
                :targets;
        }
    }
    internal War3ObjectData Objects;
    public RuntimeCommandAuraAbility(War3ObjectData objects) { Objects = objects; }
    public float DamageFactor => GetLevelFloat("DataA", 0, 0f);
    public float TechDamageFactorBonus => CommandAuraSystem.TechDamageFactorBonus(this);
    public bool AffectsMelee => GetLevelInt("DataB", 0, 1) != 0;
    public bool AffectsRanged => GetLevelInt("DataC", 0, 1) != 0;
    public bool FlatBonus => GetLevelInt("DataD", 0, 0) != 0;
    public string AuraBuffRawcode => CommandAuraSystem.BuffRawcode(this);

    public void SetTechDamageFactorBonus(float bonus)
    {
        CommandAuraSystem.SetTechDamageFactorBonus(this,bonus);
    }

    public override void OnRemove()
    {
        CommandAuraSystem.Forget(this);
        base.OnRemove();
    }

    public bool BuffMatches(AuraBuff buff)=>buff is RuntimeCommandAuraBuff command
        &&command.Matches(DamageFactor+TechDamageFactorBonus,AffectsMelee,AffectsRanged,FlatBonus);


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
