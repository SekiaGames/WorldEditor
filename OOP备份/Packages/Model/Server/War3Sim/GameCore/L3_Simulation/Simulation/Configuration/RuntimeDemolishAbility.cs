using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityDemolish（ANde）：命中建筑时按概率应用倍率与固定伤害。</summary>


public sealed class RuntimeDemolishAbility : Ability
{
    UnitDemolishProc State()=>Owner?.EcsUnit?.GetComponent<UnitDemolishProc>();
    UnitDemolishProc EnsureState(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitDemolishProc>()??u.AddComponent<UnitDemolishProc>();}return s;}
    public float ProcPercent=>GetLevelFloat("DataA",0,0);
    public float ProcChance=>Math.Clamp(ProcPercent/100f,0,1);
    public float DamageFactor=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float BonusDamage=>GetLevelFloat("DataC",0,0);
    public float DataD=>GetLevelFloat("DataD",0,0);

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
