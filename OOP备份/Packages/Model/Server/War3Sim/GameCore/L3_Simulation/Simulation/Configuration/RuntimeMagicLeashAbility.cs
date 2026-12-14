using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Magic Leash（Amls/Aerial Shackles）：持续施法期间锁定单位并按秒造成魔法伤害。
/// BuffID 的第一项属于施法者，第二项属于目标。
/// </summary>

public sealed class RuntimeMagicLeashAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal RuntimeMagicLeashBuff _casterBuff;
    internal RuntimeMagicLeashBuff _targetBuff;
    internal UnitLegacy _leashedTarget;
    internal EntityRef<War3ChainLightningBeam> _beam;
    internal double _remaining;
    internal double _damageTimer;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override float ExpectedChannelDuration=>_remaining>0
        ?(float)_remaining:NormalDuration;
    public float DamagePerSecond=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    static string Truncate(string rawcode)=>rawcode.Length>4?rawcode[..4]:rawcode;
    RuntimeConfigCache.Tokens BuffRawcodes=>GetLevelString("BuffID",0).SplitConfig(',',
        StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
    public string CasterBuffRawcode
    {
        get
        {
            RuntimeConfigCache.Tokens buffs=BuffRawcodes;
            return Truncate(buffs.ElementAtOrDefault(0)??"");
        }
    }
    public string TargetBuffRawcode
    {
        get
        {
            RuntimeConfigCache.Tokens buffs=BuffRawcodes;
            string target=buffs.ElementAtOrDefault(1)??CasterBuffRawcode;
            return Truncate(target);
        }
    }
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets!=TargetFlags.None?targets
                :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Organic
                    |TargetFlags.Alive|TargetFlags.Vulnerable;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.Removed&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)
        &&!target.Abilities.Any(ability=>ability is RuntimeMagicLeashBuff {Immobilizes:true}
            ||ability.Rawcode=="Bmlt")
        &&((AllowedTargets&TargetRules.Relations)!=TargetFlags.Enemy
            ||(Owner?.World?.AreEnemies(Owner,target)??Owner?.Team!=target.Team))
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>CheckTarget(target,point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>MagicLeashAbilitySystem.OnEffect(this,target,point);


    internal RuntimeMagicLeashBuff CreateBuff(UnitLegacy target,string rawcode,bool immobilizes)
    {
        var buff=new RuntimeMagicLeashBuff(immobilizes)
        {
            Duration=(float)_remaining+World.TickSeconds,
        };
        BuffTypeData data=objects?.GetBuff(rawcode);
        if(data!=null)buff.BindBuffObjectData(rawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(rawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=(float)_remaining+World.TickSeconds;
        return buff;
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        _remaining=0;
        _damageTimer=0;
        RemoveRuntimeBuffs();
        _leashedTarget=null;
    }

    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        RemoveRuntimeBuffs();
        base.OnRemove();
    }

    internal void RemoveRuntimeBuffs()
    {
        if(_beam.Entity is { } beam)War3ChainLightningBeamSystem.Cancel(beam);_beam=default;
        if(_casterBuff?.Owner!=null
            &&_casterBuff.Owner.Abilities.Contains(_casterBuff))
            _casterBuff.Owner.RemoveAbility(_casterBuff);
        if(_targetBuff?.Owner!=null
            &&_targetBuff.Owner.Abilities.Contains(_targetBuff))
            _targetBuff.Owner.RemoveAbility(_targetBuff);
        _casterBuff=null;
        _targetBuff=null;
    }
}

public sealed class RuntimeMagicLeashBuff(bool immobilizes) : Buff
{
    protected override void OnBuffAdd()=>MagicLeashBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>MagicLeashBuffSystem.OnBuffRemove(this);
    public override bool Positive=>!immobilizes;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Magic Leash")??"Magic Leash";
    public bool Immobilizes=>immobilizes;

}
