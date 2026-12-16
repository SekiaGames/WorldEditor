using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

using ET.OpenWC3;

/// <summary>把需要引擎行为的通用物编技能替换成可执行实现。</summary>
public sealed class RuntimeChannelAbility : Ability
{



    public AbilityTargetMode ResolveTargetMode=>ReadTargetMode();
    public float FollowThroughTime=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataA",Math.Max(1,Level),0));
    public float ArtDuration=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataD",Math.Max(1,Level),0));
    public bool DisableOtherAbilities=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataE",Math.Max(1,Level),0)!=0;
    public int Options=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataC",Math.Max(1,Level),0);
    public int ChannelTargetOptionCount=>Options;
    public string BaseOrderId=>RuntimeAbilityFactory.ReadString(ObjectData,"DataF",Math.Max(1,Level));
    public TargetFlags AllowedTargets=>GetLevelTargets();

    AbilityTargetMode ReadTargetMode()=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataB",Math.Max(1,Level),0) switch
    {
        1=>AbilityTargetMode.Unit,
        2=>AbilityTargetMode.Point,
        3=>AbilityTargetMode.UnitOrPoint,
        _=>AbilityTargetMode.None,
    };




}
