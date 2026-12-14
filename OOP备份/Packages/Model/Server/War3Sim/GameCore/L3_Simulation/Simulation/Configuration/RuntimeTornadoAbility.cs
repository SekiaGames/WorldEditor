using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityTornado（ANto）：在目标点召唤当前等级 UnitID，并维持 Dur/HeroDur
/// 的持续施法；结束时将召唤物生命归零。DotA A0NT 因而得到真实死亡守卫模型。
/// </summary>


public sealed class RuntimeTornadoAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal float _remaining;
    internal UnitLegacy _summoned;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>ChannelDuration;
    public string SummonedUnitRawcode
    {
        get
        {
            string rawcode=GetLevelString("UnitID",0);
            return rawcode.Length>4?rawcode[..4]:rawcode;
        }
    }
    public float ChannelDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public UnitLegacy LastCreatedUnit=>_summoned;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>TornadoAbilitySystem.OnEffect(this,target,point);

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
