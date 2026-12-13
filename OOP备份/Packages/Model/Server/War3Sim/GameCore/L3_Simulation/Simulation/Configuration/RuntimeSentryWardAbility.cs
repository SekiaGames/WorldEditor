using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityEvilEye (Aeye): create one ward with Beye timed invisibility.</summary>

public sealed class RuntimeSentryWardAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public string WardUnitRawcode=>GetLevelString("UnitID").SplitConfig(',')[0];
    public float WardDuration=>Math.Max(0,GetLevelFloat("Dur"));
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>SentryWardAbilitySystem.OnEffect(this,target,point);

}

public sealed class RuntimeSentryWardBuff : Buff
{
    protected override void OnBuffAdd()=>SentryWardBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>SentryWardBuffSystem.OnBuffRemove(this);
    public RuntimeSentryWardBuff() {_magic=false; TimedLife = true; }

    public override string Name=>ObjectData?.GetString("Bufftip","Sentry Ward")??"Sentry Ward";

    // UnitLegacy owns the timed-life clock; no second buff-expiration clock.
}
