using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Afra/Afrb: frost applied by ordinary weapon hits, not ACbf's spell cone.</summary>


public sealed class RuntimeFrostAttackAbility(War3ObjectData objects) : Ability
{
    public int AttackEffectPriority=>0x19; // 586ff0.
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    TargetFlags _targets;
    public override bool IsPassive=>true;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float NormalDuration {get;private set;}
    public float HeroDuration {get;private set;}
    public string FrostBuffRawcode {get;private set;}="";
    public void RefreshFrostAttackData()
    {
        int level=Math.Max(1,Level);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration));
        FrostBuffRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level).SplitConfig(',')[0];
        _targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _targets|=TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshFrostAttackData();
    public override void OnLevelDown()=>RefreshFrostAttackData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void PrepareAttack(UnitLegacy target)
    {
        if(IsDisabled||IsTechTreeLocked||Owner?.World==null||target?.Alive!=true)return;
        UnitFrostAttack frost=War3UnitBridge.GetOrAddFrostAttack(Owner);
        if(frost==null)return;
        frost.BuffRawcode=FrostBuffRawcode;
        frost.NormalDuration=NormalDuration;
        frost.HeroDuration=HeroDuration;
        frost.Targets=_targets;
        frost.Level=Math.Max(1,Level);
        frost.BuffData=objects.GetBuff(FrostBuffRawcode);
        frost.AbilityData=ObjectData;
        frost.Ability=this;
        return;
    }
}
