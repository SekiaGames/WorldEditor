using System;
namespace ET.OpenWC3.Game;

/// <summary>Adec creates both configured units and retires the coupled unit.</summary>


public sealed class RuntimeDecoupleAbility(War3ObjectData objects,Func<War3ObjectData,string,int,Vec2,float,UnitLegacy> spawn) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal Func<War3ObjectData,string,int,Vec2,float,UnitLegacy> SpawnUnit=>spawn;
    internal string UnitIdOf(string field)=>UnitId(field);
    internal bool CanSplitNow()=>CanSplit();
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override int ResolveCastOrderId(int requested)=>requested==0?0xd021d:requested;
    public override bool CheckCastOrder(int orderId)=>orderId==0xd021d;
    string UnitId(string field)=>RuntimeAbilityNumbers.ReadString(ObjectData,field,Math.Max(1,Level)).Trim();
    bool CanSplit()=>!IsDisabled&&Level>0&&Owner?.Alive==true&&!Owner.Removed&&Owner.World!=null
        &&objects.Get(UnitId("DataA"))!=null&&objects.Get(UnitId("DataB"))!=null;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>base.CheckCanUse(target,point)&&CanSplit();
    public override void OnEffect(UnitLegacy target,Vec2 point)=>DecoupleAbilitySystem.OnEffect(this,target,point);

}
