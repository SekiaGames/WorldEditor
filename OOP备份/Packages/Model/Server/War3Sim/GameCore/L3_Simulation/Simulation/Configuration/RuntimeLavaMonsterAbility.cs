using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityLavaMonster（ANlm）：立即创建 DataA 个 UnitID 单位并应用 Dur 限时生命。
/// DataB-F control native split timing, hit count, HP factor, lifetime bonus and generations.
/// </summary>


public sealed class RuntimeLavaMonsterAbility(War3ObjectData objects) : Ability
{
    UnitLavaMonster State()=>Owner?.EcsUnit?.GetComponent<UnitLavaMonster>();
    UnitLavaMonster Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitLavaMonster>()??u.AddComponent<UnitLavaMonster>();}return s;}
    List<UnitLegacy> CreatedUnits=>Ensure()?.LastCreated;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int SummonCount { get; private set; }
    public float SplitDelay { get; private set; }
    public int SplitAttackCount { get; private set; }
    public float SplitMaxHpFactor { get; private set; }
    public float SplitDurationBonus { get; private set; }
    public int SplitGenerationLimit { get; private set; }
    public float SummonedUnitDuration { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";

    public void RefreshLavaMonsterData()
    {
        int level=Math.Max(1,Level);
        SummonCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,1));
        SplitDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        SplitAttackCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataC",level,0));
        SplitMaxHpFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        SplitDurationBonus=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        SplitGenerationLimit=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataF",level,0));
        SummonedUnitDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        SummonedUnitRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(SummonedUnitRawcode.Length>4)SummonedUnitRawcode=SummonedUnitRawcode[..4];
    }
    public override void OnLevelUp()=>RefreshLavaMonsterData();
    public override void OnLevelDown()=>RefreshLavaMonsterData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        CreatedUnits.Clear();
        if(Owner?.World==null)return;
        for(int index=0;index<SummonCount;index++)
        {
            float angle=Owner.Facing+MathF.PI*2*index/Math.Max(1,SummonCount);
            Vec2 position=Owner.Pos+new Vec2(MathF.Cos(angle),MathF.Sin(angle))*48;
            UnitLegacy summoned=RuntimeAbilityFactory.SpawnSummoned(objects,Owner,
                SummonedUnitRawcode,position,SummonedUnitDuration);
            if(summoned!=null)
            {
                summoned.AddAbility(new RuntimeLavaSpawnSplit(objects,SplitDelay,SplitAttackCount,
                    SplitMaxHpFactor,SplitDurationBonus,SplitGenerationLimit-1,
                    RuntimeAbilityNumbers.ReadFloat(ObjectData,"Area",Math.Max(1,Level),0),
                    RuntimeLavaMissileSettings.Read(objects),
                    RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,Math.Max(1,Level))),null));
                CreatedUnits.Add(summoned);
            }
        }
    }
}
