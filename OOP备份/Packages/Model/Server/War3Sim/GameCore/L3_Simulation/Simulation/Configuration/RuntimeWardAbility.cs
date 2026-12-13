using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityWard（AOwd）：在目标点创建 DataA 个 UnitID 守卫。</summary>


public sealed class RuntimeWardAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public int WardCount { get; private set; }
    public float WardDuration { get; private set; }
    public string WardUnitRawcode { get; private set; }="";

    public void RefreshWardData()
    {
        int level=Math.Max(1,Level);
        WardCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,1));
        WardDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        WardUnitRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(WardUnitRawcode.Length>4)WardUnitRawcode=WardUnitRawcode[..4];
    }
    public override void OnLevelUp()=>RefreshWardData();
    public override void OnLevelDown()=>RefreshWardData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>WardAbilitySystem.OnEffect(this,target,point);

}
