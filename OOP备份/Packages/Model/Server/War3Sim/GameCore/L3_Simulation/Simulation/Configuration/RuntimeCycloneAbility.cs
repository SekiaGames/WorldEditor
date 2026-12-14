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



}



public sealed class RuntimeCycloneBuff : Buff
{
    public RuntimeCycloneBuff(bool alternateMode=true) { ExpirationRunsWhilePaused=true; _positive = false; _magic = alternateMode;  }
    // CBuffCyclone +1d8 returns 0; CBuffCycloneTwo +1d8 returns 1.
    public override string Name=>ObjectData?.GetString("Bufftip","Cyclone")??"Cyclone";

    protected override void OnBuffAdd()=>CycloneBuffSystem.OnBuffAdd(this);

    protected override void OnBuffRemove()=>CycloneBuffSystem.OnBuffRemove(this);
}
