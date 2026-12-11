using System;
using System.Collections.Generic;
using System.Linq;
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
    Vec2 _center;
    float _remaining;
    float _scanTimer;
    EntityRef<War3SpecialEffect> _cloudEffect;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>ZoneActive?_remaining:ZoneDuration;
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
    public bool ZoneActive=>_remaining>0;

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

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        ClearCloudEffect();
        RemoveZoneBuffs();
        _center=target?.Pos??point;
        _remaining=ZoneDuration;
        _scanTimer=0;
        if(ZoneActive)
        {
            Owner.Flags|=UnitFlags.Channeling;
            if(!string.IsNullOrWhiteSpace(CloudEffectArt))
            {
                // Xclf is a persistent point effect, independent of Bclf on buildings.
                // The channel owns it so every interruption can play its Death sequence.
                _cloudEffect=Owner.World.AddSpecialEffect(CloudEffectArt,_center,
                    lifeSpan:float.MaxValue);
                if (_cloudEffect.Entity is { } cloudEffect)
                {
                    cloudEffect.PlayStandAfterBirth = true;
                    cloudEffect.TeamColorIndex = Owner.TeamColorIndex;
                }
            }
        }
        Scan();
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(_remaining<=0)return;
        if(IsChanneling&&(Owner?.Alive!=true||Owner.Removed||IsDisabled
                ||Owner.Stunned||Owner.Silenced||Owner.State.Sleeping||Owner.Snared))
        {
            FinishChannel(interrupted:true);
            return;
        }
        _remaining-=dt;
        _scanTimer-=dt;
        if(_scanTimer<=0)
        {
            _scanTimer=.2f;
            Scan();
        }
        if(_remaining<=0)
        {
            _remaining=0;
            RemoveZoneBuffs();
            ClearCloudEffect();
            if(IsChanneling)FinishChannel(interrupted:false);
        }
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        _remaining=0;
        RemoveZoneBuffs();
        ClearCloudEffect();
    }

    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        _remaining=0;
        RemoveZoneBuffs();
        ClearCloudEffect();
        base.OnRemove();
    }

    void ClearCloudEffect(){if (_cloudEffect.Entity is { } cloudEffect) War3SpecialEffectSystem.Destroy(cloudEffect);_cloudEffect=default;}

    internal bool CanAffectTarget(UnitLegacy unit)=>unit?.Alive==true&&!unit.Removed
        &&(!unit.MagicImmune||unit.Invulnerable)
        &&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    internal bool Contains(UnitLegacy unit)=>ZoneActive&&CanAffectTarget(unit)
        &&Vec2.Dist(_center,unit.Pos)<=Radius;

    void Scan()
    {
        if(Owner?.World==null||!ZoneActive)return;
        List<UnitLegacy> candidates=Owner.World.RentUnitList();
        Owner.World.CollectNearbyUnits(_center,Radius,candidates);
        foreach(UnitLegacy candidate in candidates
                    .Where(Contains).OrderBy(unit=>unit.SimulationId).ToArray())
        {
            RuntimeCloudOfFogBuff existing=candidate.Abilities
                .OfType<RuntimeCloudOfFogBuff>()
                .FirstOrDefault(buff=>ReferenceEquals(buff.Zone,this));
            if(existing!=null)continue;
            var buff=new RuntimeCloudOfFogBuff(this,Contains,AttacksPrevented,
                MissChance,AttackSpeedFactor)
            {
                Duration=_remaining+World.TickSeconds,
            };
            BuffTypeData data=objects?.GetBuff(CloudBuffRawcode);
            if(data!=null)buff.BindBuffObjectData(CloudBuffRawcode,data,
                Math.Max(1,Level),Owner,this);
            else buff.BindObjectData(CloudBuffRawcode,ObjectData,
                Math.Max(1,Level));
            buff.Duration=_remaining+World.TickSeconds;
            candidate.AddAbility(buff);
        }
        Owner.World.ReturnUnitList(candidates);
    }

    void RemoveZoneBuffs()
    {
        World world=Owner?.World;
        if(world==null)return;
        foreach(UnitLegacy unit in world.Units.ToArray())
            foreach(RuntimeCloudOfFogBuff buff in unit.Abilities
                        .OfType<RuntimeCloudOfFogBuff>()
                        .Where(buff=>ReferenceEquals(buff.Zone,this)).ToArray())
                unit.RemoveAbility(buff);
    }

    static string Normalize(string rawcode)=>string.IsNullOrWhiteSpace(rawcode)
        ||rawcode=="-"?"":rawcode.Length>4?rawcode[..4]:rawcode;
}


public sealed class RuntimeCloudOfFogBuff(
    object zone,Func<UnitLegacy,bool> inside,int attacksPrevented,
    float missChance,float attackSpeedFactor) : Buff
{
    bool _silenced;
    int _appliedAttackMask;
    float _appliedAttackSpeed;

    public object Zone=>zone;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Cloud of Fog")??"Cloud of Fog";

    protected override void OnBuffAdd()
    {
        if((attacksPrevented&8)!=0)
        {
            Owner.AddState(StateModType.Silence);
            _silenced=true;
        }
        _appliedAttackMask=attacksPrevented&7;
        if(_appliedAttackMask!=0)
        {
            Owner.Weapons.UpdateAttackDisable(_appliedAttackMask,1);
        }
        _appliedAttackSpeed=attackSpeedFactor;
        Owner.AttackSpeedBonusPct+=_appliedAttackSpeed;
    }

    protected override void OnBuffRemove()
    {
        if(_silenced)Owner.RemoveState(StateModType.Silence);
        if(_appliedAttackMask!=0)Owner.Weapons.UpdateAttackDisable(_appliedAttackMask,-1);
        Owner.AttackSpeedBonusPct-=_appliedAttackSpeed;
        _silenced=false;
        _appliedAttackMask=0;
        _appliedAttackSpeed=0;
    }

    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        if(damage.IsAttack&&!damage.CannotMiss&&missChance>0
            &&Owner.World.Rng.NextSingle()<missChance)
            damage.DamageMultiplier=0;
    }

    public override void OnTick(float dt)
    {
        if(!inside(Owner))
        {
            Owner.RemoveAbility(this);
            return;
        }
        base.OnTick(dt);
    }
}
