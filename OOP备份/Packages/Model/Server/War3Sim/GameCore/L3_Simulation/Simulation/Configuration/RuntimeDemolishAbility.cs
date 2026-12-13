using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityDemolish（ANde）：命中建筑时按概率应用倍率与固定伤害。</summary>


public sealed class RuntimeDemolishAbility : Ability
{
    private float ProcPercent{get;set;}
    UnitDemolishProc State()=>Owner?.EcsUnit?.GetComponent<UnitDemolishProc>();
    UnitDemolishProc EnsureState(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitDemolishProc>()??u.AddComponent<UnitDemolishProc>();}return s;}
    public float ProcChance { get; private set; }
    public float DamageFactor { get; private set; }
    public float BonusDamage { get; private set; }
    public float DataD { get; private set; }

    public void RefreshDemolishData()
    {
        int level=Math.Max(1,Level);
        ProcPercent=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        ProcChance=Math.Clamp(ProcPercent/100f,0,1);
        DamageFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        BonusDamage=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0);
        DataD=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
    }

    public override void OnLevelUp()=>RefreshDemolishData();
    public override void OnLevelDown()=>RefreshDemolishData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData damage)
    {
        if(Level<=0||IsDisabled||IsRuntimeLocked||!damage.IsAttack
            ||target?.Alive!=true||!target.IsBuilding||Owner?.World==null)return;
        // 5866d0 -> 57b300 shares 5e3210's PRD buckets. Stream 40
        // supplies 675f70; only eligible, available attacks advance attempts.
        float threshold=CriticalStrikeSystem.NativeProcThreshold(ProcPercent,State()?.Attempts??1);
        if(Owner.World.ScriptRandom.Stream(40).NextUnit()>threshold)
        {var s=EnsureState();if(s!=null)s.Attempts++;return;}
        {var s=EnsureState();if(s!=null)s.Attempts=1;}
        damage.DamageMultiplier*=DamageFactor;
        damage.BonusAmount+=BonusDamage;
    }
}
