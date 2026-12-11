using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityEvilEye (Aeye): create one ward with Beye timed invisibility.</summary>


public sealed class RuntimeSentryWardAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public string WardUnitRawcode=>GetLevelString("UnitID").SplitConfig(',')[0];
    public float WardDuration=>Math.Max(0,GetLevelFloat("Dur"));
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||objects.Get(WardUnitRawcode)==null)return;
        var ward=RuntimeAbilityFactory.SpawnSummoned(objects,Owner,WardUnitRawcode,point,0,
            facing:WardFacing.Of(Owner.World),resolveCreationPlacement:true);
        var buff=new RuntimeSentryWardBuff();
        buff.BindBuffObjectData("Beye",objects.GetBuff("Beye"),Math.Max(1,Level),Owner,this);
        buff.Duration=WardDuration;buff.Permanent=WardDuration<=0;
        ward.AddAbility(buff);
    }
}


public sealed class RuntimeSentryWardBuff : Buff
{
    public RuntimeSentryWardBuff() {_magic=false; TimedLife = true; }

    public override string Name=>ObjectData?.GetString("Bufftip","Sentry Ward")??"Sentry Ward";
    protected override void OnBuffAdd()
    {
        Owner.AddState(StateModType.Invisible);
        Owner.TimedLifeBuffRawcode=Rawcode;
        Owner.TimedLifeRemaining=Duration>0?Duration:-1;
        War3UnitBridge.ApplyTimedLife(Owner,Rawcode,Duration>0?Duration:-1,0);
    }
    protected override void OnBuffRemove()
    {
        Owner.RemoveState(StateModType.Invisible);
        War3UnitBridge.RemoveTimedLife(Owner);
        if(Owner.TimedLifeBuffRawcode!=Rawcode)return;
        Owner.TimedLifeBuffRawcode="";Owner.TimedLifeRemaining=-1;
    }
    // UnitLegacy owns the timed-life clock; no second buff-expiration clock.
    public override void OnTick(float dt) { }
}
