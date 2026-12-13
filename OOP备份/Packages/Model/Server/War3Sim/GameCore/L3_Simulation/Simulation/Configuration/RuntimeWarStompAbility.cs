using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>War Stomp（AOws）：以施法者为中心造成魔法伤害并施加普通/英雄时长眩晕。</summary>


public sealed class RuntimeWarStompAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float Damage { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string StunBuffRawcode { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshWarStompData()
    {
        int level=Math.Max(1,Level);
        Damage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        StunBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(StunBuffRawcode.Length>4)StunBuffRawcode=StunBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Enemy
                |TargetFlags.Alive|TargetFlags.Vulnerable;
        // 6fa04514 shares immediate area dispatch 56e410 / 56a7f0 with Clap.
        _allowedTargets=TargetRules.ForEnemyArea(_allowedTargets);
    }

    public override void OnLevelUp()=>RefreshWarStompData();
    public override void OnLevelDown()=>RefreshWarStompData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public bool CanAffect(UnitLegacy target)=>Owner!=null&&target?.Alive==true&&!target.Removed
        &&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target,"AOws")
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
        &&Vec2.Dist(Owner.Pos,target.Pos)<=ConfiguredAreaOfEffect;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>WarStompAbilitySystem.OnEffect(this,target,point);

}
