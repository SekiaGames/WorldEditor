using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

using ET.OpenWC3;

/// <summary>把需要引擎行为的通用物编技能替换成可执行实现。</summary>
public sealed class RuntimeChannelAbility : Ability
{
    public override AbilityTargetMode TargetMode=>ReadTargetMode();
    public override float ExpectedChannelDuration=>FollowThroughTime;
    public float FollowThroughTime=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataA",Math.Max(1,Level),0));
    public float ArtDuration=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataD",Math.Max(1,Level),0));
    public bool DisableOtherAbilities=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataE",Math.Max(1,Level),0)!=0;
    public int Options=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataC",Math.Max(1,Level),0);
    public override int NativeChannelTargetOptions=>Options;
    public string BaseOrderId=>RuntimeAbilityFactory.ReadString(ObjectData,"DataF",Math.Max(1,Level));
    public TargetFlags AllowedTargets=>GetLevelTargets();
    protected override float ObjectDataArtLifeSpan=>ArtDuration>0
        ?ArtDuration:base.ObjectDataArtLifeSpan;
    public override void OnAdd(){ if(!string.IsNullOrWhiteSpace(BaseOrderId))OrderId=BaseOrderId; }
    AbilityTargetMode ReadTargetMode()=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataB",Math.Max(1,Level),0) switch
    {
        1=>AbilityTargetMode.Unit,
        2=>AbilityTargetMode.Point,
        3=>AbilityTargetMode.UnitOrPoint,
        _=>AbilityTargetMode.None,
    };
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
    {
        bool validUnit=target!=null&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
        return TargetMode switch
        {
            AbilityTargetMode.None=>target==null,
            AbilityTargetMode.Unit=>validUnit,
            AbilityTargetMode.Point=>target==null,
            AbilityTargetMode.UnitOrPoint=>target==null||validUnit,
            _=>false,
        };
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ChannelAbilityStateSystem.Begin(this);

    protected override void OnCastFinished(bool interrupted,bool successful)=>
        ChannelAbilityStateSystem.Finish(this);

    public override void OnRemove()
    {
        ChannelAbilityStateSystem.Clear(this);
        base.OnRemove();
    }

}

public sealed class RuntimeFanOfKnivesAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float DamagePerTarget=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataA",Math.Max(1,Level),0));
    public float MaximumTotalDamage=>RuntimeAbilityFactory.ReadFloat(ObjectData,"DataB",Math.Max(1,Level),0);
    public int MaximumNumberOfTargets=>RuntimeAbilityFactory.ConvertFloatMiniToInt(
        RuntimeAbilityFactory.ReadFloat(ObjectData,"DataC",Math.Max(1,Level),0));
    public float MaximumSpeedAdjustment=>Math.Clamp(
        RuntimeAbilityFactory.ReadFloat(ObjectData,"DataD",Math.Max(1,Level),0),0,100);
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>FanOfKnivesAbilitySystem.Begin(this,target,point);
    internal void SpawnFanArt(string art,UnitLegacy unit)=>SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

}

/// </summary>

public sealed class RuntimeBlizzardAbility(War3ObjectData objects) : Ability
{
    public const float ShardImpactDelay=.9f;
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override IReadOnlyList<string> RuntimePreloadArts=>
        string.IsNullOrWhiteSpace(ShardEffectArt)?Array.Empty<string>():new[]{ShardEffectArt};
    public override float ExpectedChannelDuration=>WaveCount*WaveDelay;
    public int WaveCount=>Math.Max(0,RuntimeAbilityFactory.ReadInt(ObjectData,"DataA",Math.Max(1,Level),0));
    public float DamagePerTarget=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataB",Math.Max(1,Level),0));
    public int ShardCount=>Math.Clamp(ToBlizzardInteger(RuntimeAbilityFactory.ReadFloat(ObjectData,"DataC",Math.Max(1,Level),0)),1,32);
    public float BuildingReduction=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataD",Math.Max(1,Level),0));
    public float DamagePerSecond=>RuntimeAbilityFactory.ReadFloat(ObjectData,"DataE",Math.Max(1,Level),0);
    public float MaximumDamagePerWave=>RuntimeAbilityFactory.ReadFloat(ObjectData,"DataF",Math.Max(1,Level),0);
    public float WaveDelay=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"Cast",Math.Max(1,Level),0));
    public string EffectRawcode=>ReadEffectRawcode(Math.Max(1,Level));
    public string ShardEffectArt { get { string art=ResolveEffectArt(EffectRawcode);
        return string.IsNullOrWhiteSpace(art)?@"Abilities\Spells\Human\Blizzard\BlizzardTarget.mdx":art; } }
    public int CompletedWaves=>BlizzardChannelSystem.CompletedWaves(this);
    internal void SetCompletedWaves(int completed)=>BlizzardChannelSystem.SetCompletedWaves(this,completed);
    internal TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets:TargetFlags.Ground|TargetFlags.Air|TargetFlags.Structure|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    // 4BE2C0 converts DataC through 052F30 before 4BD7A0 bounds it.
    // FloatMini uses mantissa/exponent shifts with x86's masked shift count;
    // preserve its signed wrap for values beyond Int32 instead of saturating.
    static int ToBlizzardInteger(float value)
    {
        uint bits=BitConverter.SingleToUInt32Bits(value);
        int exponent=(int)((bits>>23)&255);
        if(exponent<127)return 0;
        uint significand=(bits&0x7fffff)|0x800000;
        int shift=150-exponent;
        uint magnitude=shift>=0?significand>>(shift&31):significand<<((-shift)&31);
        return unchecked((int)((bits&0x80000000)!=0?0u-magnitude:magnitude));
    }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>BlizzardChannelSystem.Begin(this,point);

    protected override void OnCastFinished(bool interrupted,bool successful)=>
        BlizzardChannelSystem.Finish(this);

    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        BlizzardChannelSystem.Clear(this);
        base.OnRemove();

    }

    string ReadEffectRawcode(int level)
    {
        foreach(string field in new[]{"EfctID","EffectID","aeff"})
        {
            string value=RuntimeAbilityFactory.ReadString(
                ObjectData,field,level);
            if(!string.IsNullOrWhiteSpace(value)&&value!="-")
                return value.Length>=4?value[..4]:value;
        }
        return "";
    }

    string ResolveEffectArt(string rawcode)
    {
        if(string.IsNullOrWhiteSpace(rawcode)||objects==null)return "";
        BuffTypeData effect=objects.GetBuff(rawcode);
        if(effect==null)return "";
        foreach(string field in new[]{"EffectArt","Effectart","BuffArt","Buffart"})
        {
            string value=effect.GetString(field,"");
            if(string.IsNullOrWhiteSpace(value)||value=="_")continue;
            return value.SplitConfig(',',StringSplitOptions.TrimEntries
                |StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??"";
        }
        return "";
    }
}

/// <summary>

public sealed class RuntimeStormBoltAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override IReadOnlyList<string> RuntimePreloadArts=>
        string.IsNullOrWhiteSpace(StunEffectArt)?Array.Empty<string>():new[]{StunEffectArt};
    public float Damage=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataA",Math.Max(1,Level),0));
    public float NormalDuration=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"Dur",Math.Max(1,Level),0));
    public float HeroDuration=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"HeroDur",Math.Max(1,Level),NormalDuration));
    public string StunBuffRawcode { get { string value=RuntimeAbilityFactory.ReadString(ObjectData,"BuffID",Math.Max(1,Level));
        return value.Length>4?value[..4]:value; } }
    public string StunEffectArt=>ResolveBuffArt(StunBuffRawcode);
    internal TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets:TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public bool CanAffect(UnitLegacy target)
    {
        if(target?.Alive!=true||target.Removed)return false;
        // Missile arrival 6B2200 -> 654740 rechecks the live target.
        // Thunder Bolt's real +20C=400420 tests first reqLevel, not rank.
        var config=Owner?.World?.GameplayConfig??War3GameplayConfig.Default;
        return !target.MagicImmune
            ||config.MagicImmunesResistUltimates==0&&RequiredHeroLevel(1)>1;
    }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        CanAffect(target)&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>StormBoltAbilitySystem.OnEffect(this,target,point);

    internal void Impact(World world,UnitLegacy target,float damage,float duration,int level,string buffRawcode)
    {
        if(target?.Alive!=true)return;
        float dealt=0;
        if(damage>0)
        {
            dealt=target.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=damage,
                AttackType=AttackType.Spells,
                // CAbilityThunderBolt +42C=56D4B0 returns 1<<15.
                DamageType=DamageType.Sonic,
            });
        }
        if(CanAffect(target))
        {
            // 561860 -> 46F440 queries CBuffPause's class ID (BPSE),
            // including custom BuffID metadata on that same native class.
            var existing=target.Abilities.OfType<StunBuff>().FirstOrDefault(b=>b.NativeClassId=="BPSE");
            if(existing!=null)
            {
                existing.Caster=Owner;existing.SourceAbility=this;
                existing.RefreshDuration(duration);
            }
            else
            {
                // 561860 calls Pause init even for zero duration; 5126F0
                // leaves the timed flag off, and refresh 514770 stops it.
                var stun=new StunBuff(duration){NativeClassId="BPSE",Permanent=duration<=0};
                BuffTypeData buffData=objects?.GetBuff(buffRawcode);
                if(buffData!=null)
                    stun.BindBuffObjectData(buffRawcode,buffData,
                        level,Owner,this);
                stun.Duration=duration;
                target.AddAbility(stun);
            }
        }
        {}
    }

    string ResolveBuffArt(string rawcode)
    {
        if(string.IsNullOrWhiteSpace(rawcode)||objects==null)return "";
        BuffTypeData buff=objects.GetBuff(rawcode);
        if(buff==null)return "";
        foreach(string field in new[]{"TargetArt","Targetart","EffectArt","Effectart"})
        {
            string value=buff.GetString(field,"");
            if(string.IsNullOrWhiteSpace(value)||value=="_")continue;
            return value.SplitConfig(',',StringSplitOptions.TrimEntries
                |StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??"";
        }

        return "";
    }
}

public sealed class RuntimeSummonAbility(War3ObjectData objects,string baseCode) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal readonly List<UnitLegacy> _activeSummons=new();
    public string BaseCode=>baseCode;
    // Only actual active summon templates have a periodic computer spell policy.
    // UnitID also occurs on production, cargo, death and conversion abilities;
    // specialization alone must never grant those templates an AI cast policy.
    public bool HasComputerCastPolicy { get; } = baseCode.ToLowerInvariant() is
        "ahwe" or "ahpx" or "aosf" or "aest" or "ansg" or "ansq" or "answ"
        or "anwm" or "aslp" or "arsg" or "arsq" or "arsw" or "aosw"
        or "acs7" or "acs8" or "auin";
    public override AbilityTargetMode TargetMode=>baseCode is "AEfn" or "AUin"
        ?AbilityTargetMode.Point:AbilityTargetMode.None;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>SummonAbilitySystem.OnEffect(this,target,point);

}
