using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

using ET.OpenWC3;

/// <summary>把需要引擎行为的通用物编技能替换成可执行实现。</summary>
public sealed class RuntimeChannelAbility : Ability
{



    public AbilityTargetMode ResolveTargetMode=>ReadTargetMode();
    public float FollowThroughTime=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataA",Math.Max(1,Level),0));
    public float ArtDuration=>Math.Max(0,RuntimeAbilityFactory.ReadFloat(ObjectData,"DataD",Math.Max(1,Level),0));
    public bool DisableOtherAbilities=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataE",Math.Max(1,Level),0)!=0;
    public int Options=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataC",Math.Max(1,Level),0);
    public int ChannelTargetOptionCount=>Options;
    public string BaseOrderId=>RuntimeAbilityFactory.ReadString(ObjectData,"DataF",Math.Max(1,Level));
    public TargetFlags AllowedTargets=>GetLevelTargets();

    AbilityTargetMode ReadTargetMode()=>RuntimeAbilityFactory.ReadInt(ObjectData,"DataB",Math.Max(1,Level),0) switch
    {
        1=>AbilityTargetMode.Unit,
        2=>AbilityTargetMode.Point,
        3=>AbilityTargetMode.UnitOrPoint,
        _=>AbilityTargetMode.None,
    };




}

public sealed class RuntimeFanOfKnivesAbility : Ability
{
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

    internal void SpawnFanArt(string art,UnitLegacy unit)=>SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);


}

/// </summary>

public sealed class RuntimeBlizzardAbility(War3ObjectData objects) : Ability
{


    public const float ShardImpactDelay=.9f;
    internal War3ObjectData Objects=>objects;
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
        War3TypeData effect=objects.GetBuff(rawcode);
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
    public AbilityTargetMode ResolveTargetMode=>baseCode is "AEfn" or "AUin"
        ?AbilityTargetMode.Point:AbilityTargetMode.None;


}
