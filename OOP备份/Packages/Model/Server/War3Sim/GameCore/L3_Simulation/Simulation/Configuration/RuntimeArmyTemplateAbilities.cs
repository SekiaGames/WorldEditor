using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Unholy Frenzy（Auhf）：交战中的友军获得攻速，同时持续损失生命。</summary>


public sealed class RuntimeUnholyFrenzyAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeUnholyFrenzyAbility(War3ObjectData objects) { this.objects = objects;  }
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float AttackSpeedFactor=>GetLevelFloat("DataA",0,0);
    public float DamagePerSecond=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string FrenzyBuffRawcode=>Normalize(GetLevelString("BuffID",0));
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Organic|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {target=null;point=default;return false;}
    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)
            return false;
        target=RuntimeSpatialUnitQuery.InCastRange(Owner,CastRange).Where(unit=>Owner.World.AreAllied(Owner,unit)&&CheckTarget(unit,unit.Pos)
                &&Owner.DistanceTo(unit)<=CastRange
                &&unit.CurrentTarget() is { Alive:true } enemy
                &&Owner.World.AreEnemies(unit,enemy)
                &&!unit.Abilities.OfType<RuntimeUnholyFrenzyBuff>().Any())
            .OrderByDescending(unit=>unit.IsHero)
            .ThenBy(unit=>Owner.DistanceTo(unit))
            .ThenBy(unit=>unit.SimulationId).FirstOrDefault();
        point=target?.Pos??default;
        return target!=null&&CheckCanUse(target,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>UnholyFrenzyAbilitySystem.OnEffect(this,target,point);


    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}


public sealed class RuntimeUnholyFrenzyBuff(
    float attackSpeedFactor,float damagePerSecond) : Buff
{
    internal float AttackSpeedFactor => attackSpeedFactor;
    internal float DamagePerSecondValue => damagePerSecond;
    public override string Name=>ObjectData?.GetString("Bufftip","Unholy Frenzy")
        ??"Unholy Frenzy";
    protected override void OnBuffAdd()=>UnholyFrenzyBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>UnholyFrenzyBuffSystem.OnBuffRemove(this);
}

/// <summary>Auco turns the caster into a tracking collision payload.</summary>


public sealed class RuntimeUnstableConcoctionAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    protected override bool SpawnSpecialArtsOnCast=>false;
    public bool InFlight { get; internal set; }
    public float TargetDamage=>GetLevelFloat("DataB",0,0);
    public float FullDamageRadius=>GetLevelFloat("DataA",0,0);
    public float FullDamage=>TargetDamage;
    public float PartialDamageRadius=>GetLevelFloat("DataC",0,0);
    public float PartialDamage=>GetLevelFloat("DataD",0,0);
    public float MaximumSplashDamage=>GetLevelFloat("DataE",0,0);
    public float MovementSpeedBonus=>GetLevelFloat("DataF",0,0);
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets:TargetFlags.Air|TargetFlags.Enemy; } }

    internal static bool Matches(UnitLegacy source,UnitLegacy target,TargetFlags targets)=>MatchesTarget(source,target,targets);
    internal void ClearInFlight()=>InFlight=false;
    static bool MatchesTarget(UnitLegacy source,UnitLegacy target,TargetFlags targets)
        =>target.CanBeTargetedBy(source,targets,ignoreVisibility:true,useHeroSpellRules:true);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>!InFlight&&target?.Alive==true
        &&!target.Removed&&!target.Ethereal&&MatchesTarget(Owner,target,AllowedTargets);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
        =>TryAcquireComputerTarget(out target,out point);
    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||InFlight||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        target=RuntimeSpatialUnitQuery.InCastRange(Owner,CastRange).Where(unit=>CheckTarget(unit,unit.Pos)&&Owner.DistanceTo(unit)<=CastRange)
            .OrderBy(unit=>Owner.DistanceTo(unit)).ThenBy(unit=>unit.SimulationId).FirstOrDefault();
        point=target?.Pos??default;return target!=null&&CheckCanUse(target,point);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)=>UnstableConcoctionAbilitySystem.OnEffect(this,target,point);

    public static float LimitSplash(float damage,float maximum,int candidates)
        =>maximum!=0&&candidates>0&&damage*candidates>maximum?maximum/candidates:damage;
}
