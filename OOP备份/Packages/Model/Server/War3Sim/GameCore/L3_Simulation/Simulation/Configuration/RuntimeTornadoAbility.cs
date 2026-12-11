﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityTornado（ANto）：在目标点召唤当前等级 UnitID，并维持 Dur/HeroDur
/// 的持续施法；结束时将召唤物生命归零。DotA A0NT 因而得到真实死亡守卫模型。
/// </summary>


public sealed class RuntimeTornadoAbility(War3ObjectData objects) : Ability
{
    float _remaining;
    UnitLegacy _summoned;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>ChannelDuration;
    public string SummonedUnitRawcode { get; private set; }="";
    public float ChannelDuration { get; private set; }
    public UnitLegacy LastCreatedUnit=>_summoned;

    public void RefreshTornadoData()
    {
        int level=Math.Max(1,Level);
        SummonedUnitRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(SummonedUnitRawcode.Length>4)
            SummonedUnitRawcode=SummonedUnitRawcode[..4];
        ChannelDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
    }
    public override void OnLevelUp()=>RefreshTornadoData();
    public override void OnLevelDown()=>RefreshTornadoData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        _summoned=RuntimeAbilityFactory.SpawnSummoned(objects,Owner,SummonedUnitRawcode,point,ChannelDuration,null,null,null,true,false,null,null,null);
        _remaining=ChannelDuration;
        if(_summoned!=null&&ChannelDuration>0)
            Owner.Flags|=UnitFlags.Channeling;
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(Owner.Silenced){FinishChannel(interrupted:true);return;}
        _remaining-=dt;
        if(_remaining<=0)FinishChannel(interrupted:false);
    }
    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        _remaining=0;
        UnitLegacy summoned=_summoned;
        _summoned=null;
        // 570cb0 clears the binding, then invokes CUnit +124=67b310 with
        // zero life. It does not attribute an attack/kill to the summoner.
        if(summoned?.Alive==true&&!summoned.Retired)
            summoned.Death.QueueZeroLife019F();
    }
}
