using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAntiMagicShell（Aams）：反召唤伤害，或为普通单位建立魔法吸收层。</summary>


public sealed class RuntimeAntiMagicShellAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float SummonedUnitDamage=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float MagicDamageReduction=>Math.Clamp(GetLevelFloat("DataB",0,0),0,1);
    public float ShieldLife=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public float ManaLoss=>Math.Max(0,GetLevelFloat("DataD",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string ShellBuffRawcode { get {
        var buffs=GetLevelString("BuffID",0)
            .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        // Original 6112f0 selects buff index 1 when DataC supplies an absorb pool.
        return Normalize(buffs.ElementAtOrDefault(ShieldLife>0&&buffs.Length>1?1:0)); } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if((targets&TargetRules.Relations)==0)targets|=TargetRules.Relations;
        if((targets&TargetRules.Shapes)==0)targets|=TargetFlags.Ground|TargetFlags.Air;
        return targets|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
        &&(target.Identity.Is(Classification.Summoned)
            ||War3UnitBridge.FindAntiMagicShell(target)==null);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>AntiMagicShellAbilitySystem.OnEffect(this,target,point);


    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}





