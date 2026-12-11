﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityWard（AOwd）：在目标点创建 DataA 个 UnitID 守卫。</summary>


public sealed class RuntimeWardAbility(War3ObjectData objects) : Ability
{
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
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||WardCount<=0)return;
        float facing=RuntimeAbilityFactory.WardCreationFacing(Owner.World);
        string buffRawcode=BuffRawcodes.FirstOrDefault()??"BOwd";
        for(int index=0;index<WardCount;index++)
        {
            RuntimeAbilityFactory.SpawnSummoned(objects,Owner,
                // 56e890→65a140 creates every ward at the same request;
                // CUnit +1ac/+d8/+dc resolves placement before presence.
                WardUnitRawcode,point,0,facing:facing,resolveCreationPlacement:true,initialize:ward=>
                {
                    // 562140 defaults to BOwd; 3cdc00/515320 bind the first level BuffID.
                    // 5126f0 registers expiration only for positive duration.
                    var life=WardDuration>0?new RuntimeTimedLifeAbility(WardDuration)
                        :new RuntimeTimedLifeAbility();
                    life.BindBuffObjectData(buffRawcode,objects.GetBuff(buffRawcode),
                        Math.Max(1,Level),Owner,this);
                    life.ApplyDuration(WardDuration,WardDuration);
                    ward.TimedLifeBuffRawcode=buffRawcode;
                    ward.AddAbility(life);
                });
        }
    }
}
