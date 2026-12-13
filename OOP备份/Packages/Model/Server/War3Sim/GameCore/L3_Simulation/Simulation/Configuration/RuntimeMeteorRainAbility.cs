using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeMeteorRainAbility(War3ObjectData objects) : Ability
{
    // 单颗流星落地后的爆炸半径（小范围，区别于"流星可落点"的大目标区）。
    const float MeteorImpactRadius=90f;
    const float MeteorMinDelay=.35f, MeteorMaxDelay=1.1f;
    internal const float MeteorWaveDuration=MeteorMaxDelay+.2f;

    TargetFlags _allowedTargets;
    IReadOnlyList<string> _runtimePreloadArts=Array.Empty<string>();
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>WaveCount*MeteorWaveDuration;
    public override IReadOnlyList<string> RuntimePreloadArts=>_runtimePreloadArts;
    public int WaveCount { get; private set; }        // DataC: 波数
    public float DamagePerTarget { get; private set; } // DataB
    public int MeteorCount { get; private set; }       // DataA: 每波流星数
    public float BuildingReduction { get; private set; } // DataD
    public float DamagePerSecond { get; private set; } // DataE (未用)
    public float MaximumDamagePerWave { get; private set; } // DataF
    public float WaveDelay { get; private set; }       // Cast
    public string EffectRawcode { get; private set; }="";
    public string MeteorEffectArt { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;
    public int CompletedWaves=>MeteorRainSystem.CompletedWaves(this);

    public void RefreshMeteorRainData()
    {
        int level=Math.Max(1,Level);
        MeteorCount=Math.Max(0,
            RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        DamagePerTarget=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        WaveCount=Math.Max(0,
            RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,0));
        BuildingReduction=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0));
        DamagePerSecond=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0));
        MaximumDamagePerWave=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataF",level,0));
        WaveDelay=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"Cast",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        EffectRawcode=ReadEffectRawcode(level);
        MeteorEffectArt=ResolveEffectArt(EffectRawcode);
        // 回落链: 流星 Buff 美术 -> 区域美术 -> 施法美术 -> 硬编码流星模型
        if(string.IsNullOrWhiteSpace(MeteorEffectArt))
            MeteorEffectArt=AreaEffectArts.FirstOrDefault(a=>!string.IsNullOrWhiteSpace(a))
                ??SpecialArts.FirstOrDefault(a=>!string.IsNullOrWhiteSpace(a))
                ??@"Abilities\Spells\Other\Meteor\Meteor.mdx";
        _runtimePreloadArts=string.IsNullOrWhiteSpace(MeteorEffectArt)
            ?Array.Empty<string>():new[]{MeteorEffectArt};
    }

    public override void OnLevelUp()=>RefreshMeteorRainData();
    public override void OnLevelDown()=>RefreshMeteorRainData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        MeteorRainSystem.Begin(this,point);


    protected override void OnCastFinished(bool interrupted,bool successful)=>
        MeteorRainSystem.Finish(this);

    string ReadEffectRawcode(int level)
    {
        foreach(string field in new[]{"EfctID","EffectID","aeff"})
        {
            string value=RuntimeAbilityNumbers.ReadString(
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

    public struct PendingMeteor(Vec2 Position,float Timer)
    {
        public Vec2 Position=Position;
        public float Timer=Timer;
    }
}
