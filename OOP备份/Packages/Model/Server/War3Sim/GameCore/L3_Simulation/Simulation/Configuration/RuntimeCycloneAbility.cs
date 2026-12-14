using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Acyc/ACcy: lifts an organic ground enemy, disables it, and makes it untargetable.</summary>


public sealed class RuntimeCycloneAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float NormalDuration=>GetLevelFloat("Dur",0,0);
    public float HeroDuration=>GetLevelFloat("HeroDur",0,NormalDuration);
    public bool AlternateModeAllowed=>GetLevelFloat("DataA",0,0)!=0;
    public string CycloneBuffRawcode { get { string value=GetLevelString("BuffID",0)
            .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).FirstOrDefault()??"";
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Enemy|TargetFlags.Organic|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.IsBuilding&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>CycloneAbilitySystem.OnEffect(this,target,point);

}



public sealed class RuntimeCycloneBuff : Buff
{
    readonly bool alternateMode;
    public RuntimeCycloneBuff(bool alternateMode=true) { ExpirationRunsWhilePaused=true; _positive = false; this.alternateMode = alternateMode;  }
    // CBuffCyclone +1d8 returns 0; CBuffCycloneTwo +1d8 returns 1.
    public override bool Magic=>alternateMode;
    public override string Name=>ObjectData?.GetString("Bufftip","Cyclone")??"Cyclone";

    protected override void OnBuffAdd()=>CycloneBuffSystem.OnBuffAdd(this);

    protected override void OnBuffRemove()=>CycloneBuffSystem.OnBuffRemove(this);
}
