using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>
/// Cloud of Fog（Aclf）：在目标点维持范围云区，并按 DataA 禁止攻击类型。
/// 地图扩展字段 DataB/DataC 分别作为普攻落空概率和攻击速度增量。
/// </summary>


public sealed class RuntimeCloudOfFogAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeCloudOfFogAbility(War3ObjectData objects) { this.objects = objects;  }
    TargetFlags _allowedTargets;
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>ZoneActive
        ?CloudOfFogSystem.Remaining(this):ZoneDuration;
    public int AttacksPrevented { get; private set; }
    public float MissChance { get; private set; }
    public float AttackSpeedFactor { get; private set; }
    public float ZoneDuration { get; private set; }
    public float Radius { get; private set; }
    public string CloudBuffRawcode { get; private set; }="";
    public string CloudEffectArt { get; private set; }="";
    public override IReadOnlyList<string> RuntimePreloadArts=>string.IsNullOrWhiteSpace(CloudEffectArt)
        ?Array.Empty<string>():new[]{CloudEffectArt};
    public TargetFlags AllowedTargets=>_allowedTargets;
    public bool ZoneActive=>CloudOfFogSystem.ZoneActive(this);

    public void RefreshCloudOfFogData()
    {
        int level=Math.Max(1,Level);
        AttacksPrevented=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0);
        MissChance=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0),0,1);
        AttackSpeedFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0);
        ZoneDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,ConfiguredAreaOfEffect));
        CloudBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level));
        string effectId=Normalize(RuntimeAbilityNumbers.ReadString(ObjectData,"EfctID",level));
        CloudEffectArt=objects?.GetBuff(effectId)?.GetString("Effectart","")??"";
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive;
    }

    public override void OnLevelUp()=>RefreshCloudOfFogData();
    public override void OnLevelDown()=>RefreshCloudOfFogData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        CloudOfFogSystem.Begin(this,target,point);

    protected override void OnCastFinished(bool interrupted,bool successful)=>
        CloudOfFogSystem.Finish(this);

    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        CloudOfFogSystem.Finish(this);
        base.OnRemove();
    }

    static string Normalize(string rawcode)=>string.IsNullOrWhiteSpace(rawcode)
        ||rawcode=="-"?"":rawcode.Length>4?rawcode[..4]:rawcode;
}


public sealed class RuntimeCloudOfFogBuff(
    object zone,Func<UnitLegacy,bool> inside,int attacksPrevented,
    float missChance,float attackSpeedFactor) : Buff
{
    internal int AttacksPrevented=>attacksPrevented;
    internal float AttackSpeedFactor=>attackSpeedFactor;

    public object Zone=>zone;
    internal bool Contains(UnitLegacy unit) => inside(unit);
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Cloud of Fog")??"Cloud of Fog";

    protected override void OnBuffAdd()=>CloudOfFogBuffSystem.OnBuffAdd(this);

    protected override void OnBuffRemove()=>CloudOfFogBuffSystem.OnBuffRemove(this);

    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        if(damage.IsAttack&&!damage.CannotMiss&&missChance>0
            &&Owner.World.Rng.NextSingle()<missChance)
            damage.DamageMultiplier=0;
    }

}
