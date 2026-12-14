using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Flame Strike（AHfs）：高伤阶段、余烬阶段和每波总伤害上限。</summary>


public sealed class RuntimeFlameStrikeAbility(War3ObjectData objects) : Ability
{
    public string EmberArt{get {
        string effectId=GetLevelString("EfctID",0)
            .SplitConfig(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()??"";
        return objects?.GetBuff(effectId)?.GetString("EffectArt","")
            .SplitConfig(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()??""; } }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    // SpecialArt is a list of alternative eruption models, not simultaneous layers.
    protected override bool SpawnSpecialArtsOnCast=>false;
    public override IReadOnlyList<string> RuntimePreloadArts=>
        string.IsNullOrWhiteSpace(EmberArt)?Array.Empty<string>():new[]{EmberArt};
    protected override float ObjectDataArtLifeSpan=>TotalDuration>0
        ?TotalDuration:base.ObjectDataArtLifeSpan;
    public float FullDamage => Math.Max(0, GetLevelFloat("DataA", 0, 0f));
    public float FullDamageInterval => Math.Max(World.TickSeconds, GetLevelFloat("DataB", 0, 1f));
    public float HalfDamage => Math.Max(0, GetLevelFloat("DataC", 0, 0f));
    public float HalfDamageInterval => Math.Max(World.TickSeconds, GetLevelFloat("DataD", 0, 1f));
    public float BuildingDamageFactor => Math.Max(0, GetLevelFloat("DataE", 0, 1f));
    public float MaximumDamagePerWave => Math.Max(0, GetLevelFloat("DataF", 0, 0f));
    public float TotalDuration => Math.Max(0, GetLevelFloat("Dur", 0, 0f));
    public War3ObjectData Objects=>objects;
    public float FullDamageDuration => Math.Clamp(GetLevelFloat("HeroDur", 0, TotalDuration), 0, TotalDuration);
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>FlameStrikeAbilitySystem.OnEffect(this,target,point);

}
