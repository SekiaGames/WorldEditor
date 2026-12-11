using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Acyc/ACcy: lifts an organic ground enemy, disables it, and makes it untargetable.</summary>


public sealed class RuntimeCycloneAbility(War3ObjectData objects) : Ability
{
    TargetFlags _targets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public bool AlternateModeAllowed { get; private set; }
    public string CycloneBuffRawcode { get; private set; }="";

    public void RefreshCycloneData()
    {
        int level=Math.Max(1,Level);
        NormalDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0);
        HeroDuration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration);
        AlternateModeAllowed=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0)!=0;
        CycloneBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level).SplitConfig(',',
                StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .FirstOrDefault()??"";
        if(CycloneBuffRawcode.Length>4)CycloneBuffRawcode=CycloneBuffRawcode[..4];
        _targets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_targets==TargetFlags.None)
            _targets=TargetFlags.Ground|TargetFlags.Enemy|TargetFlags.Organic
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshCycloneData();
    public override void OnLevelDown()=>RefreshCycloneData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.IsBuilding&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)
        &&target.CanBeTargetedBy(Owner,_targets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        // 49ca10 calls 4713d0 for physical then magic, with both signs enabled.
        // Aura and timed-life buffs are excluded; AutoDispel is not a restriction.
        foreach(Buff old in target.Abilities.OfType<Buff>()
                    .Where(buff=>buff.Physical&&!buff.Aura&&!buff.TimedLife).ToArray())
            target.RemoveAbility(old);
        foreach(Buff old in target.Abilities.OfType<Buff>()
                    .Where(buff=>buff.Magic&&!buff.Aura&&!buff.TimedLife).ToArray())
            target.RemoveAbility(old);
        bool alternate=AlternateModeAllowed&&!(Owner?.World?.GameplayConfigOrNull?.CycloneStasis??false);
        var buff=new RuntimeCycloneBuff(alternate);
        BuffTypeData data=objects?.GetBuff(CycloneBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(CycloneBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(CycloneBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.Caster=Owner;buff.SourceAbility=this;
        // Original 4acda0 retains signed duration; 4bd330 forwards it to 5126f0.
        buff.Duration=target.UsesHeroSpellRules?HeroDuration:NormalDuration;
        buff.Permanent=buff.Duration<=0;
        target.AddAbility(buff);
    }
}



public sealed class RuntimeCycloneBuff : Buff
{
    readonly bool alternateMode;
    public RuntimeCycloneBuff(bool alternateMode=true) { ExpirationRunsWhilePaused=true; _positive = false; this.alternateMode = alternateMode;  }
    float _oldHeight;
    bool _applied;
    // CBuffCyclone +1d8 returns 0; CBuffCycloneTwo +1d8 returns 1.
    public override bool Magic=>alternateMode;
    public override string Name=>ObjectData?.GetString("Bufftip","Cyclone")??"Cyclone";

    protected override void OnBuffAdd()
    {
        if(_applied)return;
        _oldHeight=Owner.FlyHeight;
        Owner.FlyHeight=Math.Max(_oldHeight,150f);
        Owner.AddState(StateModType.Stun);
        Owner.AddState(StateModType.Invulnerable);
        Owner.AddState(StateModType.DisableUnitCollision);
        Owner.AddState(StateModType.InternalPause);
        _applied=true;
    }

    protected override void OnBuffRemove()
    {
        if(!_applied)return;
        Owner.RemoveState(StateModType.InternalPause);
        Owner.RemoveState(StateModType.DisableUnitCollision);
        Owner.RemoveState(StateModType.Invulnerable);
        Owner.RemoveState(StateModType.Stun);
        Owner.FlyHeight=_oldHeight;
        _applied=false;
    }
}
