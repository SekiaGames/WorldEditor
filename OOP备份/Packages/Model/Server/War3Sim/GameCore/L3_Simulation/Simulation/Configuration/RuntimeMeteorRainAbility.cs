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

    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>WaveCount*MeteorWaveDuration;
    public override IReadOnlyList<string> RuntimePreloadArts=>
        string.IsNullOrWhiteSpace(MeteorEffectArt)?Array.Empty<string>():new[]{MeteorEffectArt};
    public int WaveCount=>Math.Max(0,GetLevelInt("DataC",0,0));
    public float DamagePerTarget=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public int MeteorCount=>Math.Max(0,GetLevelInt("DataA",0,0));
    public float BuildingReduction=>Math.Max(0,GetLevelFloat("DataD",0,0));
    public float DamagePerSecond=>Math.Max(0,GetLevelFloat("DataE",0,0));
    public float MaximumDamagePerWave=>Math.Max(0,GetLevelFloat("DataF",0,0));
    public float WaveDelay=>Math.Max(0,GetLevelFloat("Cast",0,0));
    public string EffectRawcode=>ReadEffectRawcode(Math.Max(1,Level));
    public string MeteorEffectArt { get {
        string art=ResolveEffectArt(EffectRawcode);
        if(string.IsNullOrWhiteSpace(art))
            art=AreaEffectArts.FirstOrDefault(a=>!string.IsNullOrWhiteSpace(a))
                ??SpecialArts.FirstOrDefault(a=>!string.IsNullOrWhiteSpace(a))
                ??@"Abilities\Spells\Other\Meteor\Meteor.mdx";
        return art; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets:TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    public int CompletedWaves=>MeteorRainSystem.CompletedWaves(this);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        MeteorRainSystem.Begin(this,point);


    protected override void OnCastFinished(bool interrupted,bool successful)=>
        MeteorRainSystem.Finish(this);

    string ReadEffectRawcode(int level)
    {
        foreach(string field in new[]{"EfctID","EffectID","aeff"})
        {
            string value=GetLevelString(field,0);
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
