using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityLavaMonster（ANlm）：立即创建 DataA 个 UnitID 单位并应用 Dur 限时生命。
/// DataB-F control native split timing, hit count, HP factor, lifetime bonus and generations.
/// </summary>


public sealed class RuntimeLavaMonsterAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    UnitLavaMonster State()=>Owner?.EcsUnit?.GetComponent<UnitLavaMonster>();
    UnitLavaMonster Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitLavaMonster>()??u.AddComponent<UnitLavaMonster>();}return s;}
    internal List<UnitLegacy> CreatedUnits=>Ensure()?.LastCreated;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int SummonCount=>Math.Max(0,GetLevelInt("DataA",0,1));
    public float SplitDelay=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public int SplitAttackCount=>Math.Max(0,GetLevelInt("DataC",0,0));
    public float SplitMaxHpFactor=>Math.Max(0,GetLevelFloat("DataD",0,0));
    public float SplitDurationBonus=>Math.Max(0,GetLevelFloat("DataE",0,0));
    public int SplitGenerationLimit=>Math.Max(0,GetLevelInt("DataF",0,0));
    public float SummonedUnitDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public string SummonedUnitRawcode { get { string value=GetLevelString("UnitID",0);
        return value.Length>4?value[..4]:value; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>LavaMonsterAbilitySystem.OnEffect(this,target,point);

}
