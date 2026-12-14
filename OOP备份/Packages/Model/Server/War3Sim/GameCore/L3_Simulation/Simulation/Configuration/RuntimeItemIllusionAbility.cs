using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Item Illusion（AIil）：复制目标单位，应用出伤/承伤倍率并赋予限时生命。</summary>


public sealed class RuntimeItemIllusionAbility : Ability
{
    internal War3ObjectData Objects=>_objects;
    internal War3ObjectData _objects;
    public RuntimeItemIllusionAbility(War3ObjectData objects) { _objects = objects; _incomingDamagePriority = 3; }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DamageDealtFactor=>Math.Max(0,GetLevelFloat("DataA",0,1));
    public float DamageReceivedFactor=>Math.Max(0,GetLevelFloat("DataB",0,1));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string IllusionBuffRawcode=>RuntimeIllusionModifierBuff.ReadBuffRawcode(ObjectData,Math.Max(1,Level));
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Air|TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    public UnitLegacy LastCreatedIllusion { get; internal set; }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.IsBuilding
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ItemIllusionAbilitySystem.OnEffect(this,target,point);

}


public class RuntimeIllusionModifierBuff : Buff
{
    readonly float damageDealtFactor;
    readonly float damageReceivedFactor;
    readonly string buffTipFallback;
    public RuntimeIllusionModifierBuff(
    float damageDealtFactor,float damageReceivedFactor,string buffTipFallback="Illusion") {_magic=false; this.damageDealtFactor=damageDealtFactor; this.damageReceivedFactor=damageReceivedFactor; this.buffTipFallback=buffTipFallback; _spellStealable=false; TimedLife=true; }

    internal static string ReadBuffRawcode(IRuntimeObjectData data,int level)
    {
        // Extended custom abilities can have more levels than the inherited
        // BuffID list. Preserve its last authored entry instead of losing the
        // buff identity (and death art) at those higher levels.
        for(int configured=Math.Max(1,level);configured>=1;configured--)
        {
            string value=data?.GetString("BuffID",configured,0,null);
            if(value==null)continue;
            value=value.Trim();
            if(value is "" or "_" or "-")return "";
            return value.Length>4?value[..4]:value;
        }
        return "";
    }
    public override string Name=>ObjectData?.GetString(
        "Bufftip",buffTipFallback)??buffTipFallback;
    public float DamageDealtFactor=>damageDealtFactor;
    public float DamageReceivedFactor=>damageReceivedFactor;
    internal float ArtLifeSpan=>ObjectDataArtLifeSpan;

    public override void ModifyIncomingDamage(ref DamageData damage)
        => damage.DamageMultiplier*=DamageReceivedFactor;
    // Native timed-life traits: ordinary dispels cannot strip damage factors
    // from an image that survives their separate summon-damage packet.
    public override bool AutoDispel=>false;

    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    // The unit's timed-life clock owns expiry. A second Buff clock can strip
    // this modifier one tick before the image actually dies.
    public override void OnDeath()
    {
        IllusionModifierBuffSystem.OnDeath(this);
        base.OnDeath();
    }
    public void ApplyOutgoingDamage(ref DamageData d)=>
        d.DamageMultiplier*=damageDealtFactor;
}
