using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Acyc/ACcy: lifts an organic ground enemy, disables it, and makes it untargetable.</summary>


public sealed class RuntimeCycloneAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    TargetFlags _targets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public bool AlternateModeAllowed { get; private set; }
    public string CycloneBuffRawcode { get; private set; }="";

    public void RefreshCycloneData()
    {
        int level=Math.Max(1,Level);
        NormalDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0);
        HeroDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration);
        AlternateModeAllowed=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0)!=0;
        CycloneBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level).SplitConfig(',',
                StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .FirstOrDefault()??"";
        if(CycloneBuffRawcode.Length>4)CycloneBuffRawcode=CycloneBuffRawcode[..4];
        _targets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_targets==TargetFlags.None)
            _targets=TargetFlags.Ground|TargetFlags.Enemy|TargetFlags.Organic
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshCycloneData();
    public override void OnLevelDown()=>RefreshCycloneData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.IsBuilding&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)
        &&target.CanBeTargetedBy(Owner,_targets,useHeroSpellRules:true);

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
