using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Purge（Aprg）：驱散魔法，DataC 伤害召唤物、DataF 消耗法力。
/// DataA/B 为移速/攻速恢复阶段数，DataD/E 为普通/英雄固定时间。
/// </summary>


public sealed class RuntimePurgeAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    /// <summary>DataD：普通单位固定时间。</summary>
    public float UnitPauseDuration=>Math.Max(0,GetLevelFloat("DataD",0,0));
    /// <summary>DataE：英雄固定时间。</summary>
    public float HeroPauseDuration=>Math.Max(0,GetLevelFloat("DataE",0,0));
    public float SummonedUnitDamage=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public float MoveSpeedFactor=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float AttackSpeedFactor=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float ManaLoss=>Math.Max(0,GetLevelFloat("DataF",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string PurgeBuffRawcode
    {
        get
        {
            string rawcode=GetLevelString("BuffID",0);
            return rawcode.Length>4?rawcode[..4]:rawcode;
        }
    }
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if(targets==TargetFlags.None)
                targets=TargetFlags.Ground|TargetFlags.Air
                    |TargetRules.Relations
                    |TargetFlags.Alive|TargetFlags.Vulnerable;
            return targets;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        World world=Owner?.World;
        if(world==null||IsDisabled||Level<=0||CdRemaining>0||Owner.Mana<ManaCost)return false;
        int Score(UnitLegacy unit)
        {
            bool enemy=world.AreEnemies(Owner,unit);
            bool usefulMagic=unit.Abilities.OfType<Buff>()
                .Any(buff=>buff.Magic&&buff.AutoDispel&&buff.Positive==enemy);
            if(enemy&&(unit.IsIllusion||unit.Identity.Is(Classification.Summoned)))return 4;
            if(usefulMagic)return 3;
            if(enemy&&!unit.Abilities.OfType<RuntimePurgeBuff>().Any()
                &&(Owner.CurrentTarget()!=null||unit.CurrentTarget()!=null))return 1;
            return 0;
        }
        target=RuntimeSpatialUnitQuery.InCastRange(Owner,CastRange).Where(unit=>Owner.DistanceTo(unit)<=CastRange
                &&Score(unit)>0&&CheckCanUse(unit,unit.Pos))
            .OrderByDescending(Score).ThenBy(unit=>Owner.DistanceTo(unit))
            .ThenBy(unit=>unit.SimulationId).FirstOrDefault();
        point=target?.Pos??default;return target!=null;
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>PurgeAbilitySystem.OnEffect(this,target,point);

}


public class RuntimePurgeBuff : Buff
{
    internal float InitialMoveSpeedFactor { get; }
    internal float InitialAttackSpeedFactor { get; }
    internal float SlowDuration { get; }
    internal float PauseDuration { get; }
    internal bool _spellStealable;
    public RuntimePurgeBuff(
    float moveSpeedFactor,float attackSpeedFactor,float slowDuration,float pauseDuration=0,bool spellStealable=true)
    {
        _magic=false;
        InitialMoveSpeedFactor=moveSpeedFactor;
        InitialAttackSpeedFactor=attackSpeedFactor;
        SlowDuration=slowDuration;
        PauseDuration=pauseDuration;
        _spellStealable=spellStealable;
        _positive=false;
    }

    public override bool AutoDispel=>false;
    public override bool SpellStealable=>_spellStealable;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Purge")??"Purge";

    protected override void OnBuffAdd()=>PurgeSystem.OnBuffAdd(this);

    protected override void OnBuffRemove()=>PurgeSystem.OnBuffRemove(this);
}
