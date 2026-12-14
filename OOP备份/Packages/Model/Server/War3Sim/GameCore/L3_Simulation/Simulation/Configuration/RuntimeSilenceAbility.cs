using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>ANsi: area control mask, miss chance and signed speed modifiers.</summary>


public sealed class RuntimeSilenceAbility(War3ObjectData objects) : Ability
{
    internal TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if((targets&TargetRules.Relations)==0)
                targets|=TargetFlags.Enemy;
            return targets|TargetFlags.Alive|TargetFlags.Vulnerable;
        }
    }
    internal War3ObjectData Objects=>objects;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.UnitOrPoint;
    public int AttacksPrevented=>GetLevelInt("DataA",0,0);
    public float MissChance=>GetLevelFloat("DataB",0,0);
    // 4e36d0 -> 4fab00/512d90 forwards DataC/DataD unchanged.
    // These are signed modifiers, not positive reduction magnitudes.
    public float MoveSpeedFactor=>GetLevelFloat("DataC",0,0);
    public float AttackSpeedFactor=>GetLevelFloat("DataD",0,0);
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string SilenceBuffRawcode
    {
        get
        {
            string rawcode=GetLevelString("BuffID",0);
            return rawcode.Length>4?rawcode[..4]:rawcode;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        ||target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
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
