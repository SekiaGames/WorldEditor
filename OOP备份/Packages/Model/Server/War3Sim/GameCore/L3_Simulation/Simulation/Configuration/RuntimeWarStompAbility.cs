using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>War Stomp（AOws）：以施法者为中心造成魔法伤害并施加普通/英雄时长眩晕。</summary>


public sealed class RuntimeWarStompAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float Damage=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string StunBuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public bool CanAffect(UnitLegacy target)=>Owner!=null&&target?.Alive==true&&!target.Removed
        &&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target,"AOws")
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
        &&Vec2.Dist(Owner.Pos,target.Pos)<=ConfiguredAreaOfEffect;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>WarStompAbilitySystem.OnEffect(this,target,point);

}
