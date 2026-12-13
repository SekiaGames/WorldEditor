using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>ANsi: area control mask, miss chance and signed speed modifiers.</summary>


public sealed class RuntimeSilenceAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    internal TargetFlags AllowedTargets=>_allowedTargets;
    internal War3ObjectData Objects=>objects;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.UnitOrPoint;
    public int AttacksPrevented { get; private set; }
    public float MissChance { get; private set; }
    public float MoveSpeedFactor { get; private set; }
    public float AttackSpeedFactor { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SilenceBuffRawcode { get; private set; }="";

    public void RefreshSilenceData()
    {
        int level=Math.Max(1,Level);
        AttacksPrevented=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0);
        MissChance=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        // 4e36d0 -> 4fab00/512d90 forwards DataC/DataD unchanged.
        // These are signed modifiers, not positive reduction magnitudes.
        MoveSpeedFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        AttackSpeedFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        SilenceBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(SilenceBuffRawcode.Length>4)
            SilenceBuffRawcode=SilenceBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshSilenceData();
    public override void OnLevelDown()=>RefreshSilenceData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        ||target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>SilenceAbilitySystem.OnEffect(this,target,point);

}


public sealed class RuntimeSilenceBuff : Buff
{
    readonly int _attacksPrevented;
    readonly float _missChance;
    readonly float _moveSpeedFactor;
    readonly float _attackSpeedFactor;
    public RuntimeSilenceBuff(int attacksPrevented,float missChance=0,
    float moveSpeedFactor=0,float attackSpeedFactor=0)
    {
        _attacksPrevented=attacksPrevented;
        _missChance=missChance;
        _moveSpeedFactor=moveSpeedFactor;
        _attackSpeedFactor=attackSpeedFactor;
        _positive=false;
    }

    internal int AttacksPrevented=>_attacksPrevented;
    public float MissChance=>_missChance;
    public float MoveSpeedFactor=>_moveSpeedFactor;
    public float AttackSpeedFactor=>_attackSpeedFactor;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Silence")??"Silence";
    protected override void OnBuffAdd()=>SilenceBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>SilenceBuffSystem.OnBuffRemove(this);
    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        // Same attack-miss bridge used by Curse/Drunken Haze/Cloud of Fog.
        if(damage.IsAttack&&!damage.CannotMiss&&_missChance>0&&Owner.World.Rng.NextSingle()<_missChance)
            damage.DamageMultiplier=0;
    }
}
