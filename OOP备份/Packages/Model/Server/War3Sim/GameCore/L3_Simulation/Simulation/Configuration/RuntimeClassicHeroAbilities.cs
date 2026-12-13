using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Healing Wave（AOhw）：从首个友军开始，按距离确定性跳跃并逐跳衰减。</summary>

public sealed class RuntimeHealingWaveAbility : Ability
{
    protected override bool SpawnTargetArtsOnCast=>false;
    internal TargetFlags _targets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float InitialHealing { get; private set; }
    public int TargetCount { get; private set; }
    public float LossFactor { get; private set; }
    public void RefreshHealingWaveData()
    {
        int level=Math.Max(1,Level);
        InitialHealing=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        TargetCount=Math.Max(1,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,1));
        LossFactor=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0),0,1);
        _targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_targets==TargetFlags.None)_targets=TargetFlags.Ground|TargetFlags.Air
            |TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive;
    }
    public override void OnLevelUp()=>RefreshHealingWaveData();
    public override void OnLevelDown()=>RefreshHealingWaveData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>CanHealTarget(Owner,target,_targets);
    internal static bool CanHealTarget(UnitLegacy caster,UnitLegacy target,TargetFlags targets)
    {
        if(target?.Alive!=true||target.Removed||target.Life>=target.MaxLife)return false;
        return target.CanBeTargetedBy(caster,targets,useHeroSpellRules:true);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)=>HealingWaveAbilitySystem.OnEffect(this,target,point);

}

/// <summary>Death and Decay（AUdd）：引导期间每秒按最大生命百分比伤害区域目标。</summary>

public sealed class RuntimeDeathAndDecayAbility(War3ObjectData objects=null) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal TargetFlags _targets;
    UnitDeathAndDecayChannel State()=>Owner?.EcsUnit?.GetComponent<UnitDeathAndDecayChannel>();
    UnitDeathAndDecayChannel Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitDeathAndDecayChannel>()??u.AddComponent<UnitDeathAndDecayChannel>();}return s;}
    internal Vec2 _point{get=>State()?.Point??default;set{var s=Ensure();if(s!=null)s.Point=value;}}
    internal float _remaining{get=>State()?.Remaining??0;set{var s=Ensure();if(s!=null)s.Remaining=value;}}
    internal float _tickRemaining{get=>State()?.TickRemaining??0;set{var s=Ensure();if(s!=null)s.TickRemaining=value;}}
    internal float _area{get=>State()?.Area??0;set{var s=Ensure();if(s!=null)s.Area=value;}}
    internal float _fraction{get=>State()?.Fraction??0;set{var s=Ensure();if(s!=null)s.Fraction=value;}}
    internal TargetFlags _castTargets{get=>State()?.CastTargets??TargetFlags.None;set{var s=Ensure();if(s!=null)s.CastTargets=value;}}
    internal string BuffRawcode{get=>State()?.BuffRawcode??"";set{var s=Ensure();if(s!=null)s.BuffRawcode=value;}}
    internal EntityRef<War3SpecialEffect> _areaArt{get=>State()?.AreaArt??default;set{var s=Ensure();if(s!=null)s.AreaArt=value;}}
    internal Dictionary<UnitLegacy,RuntimeDeathDecayBuff> _members=>Ensure()?.Members;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>Duration;
    public float LifeFractionPerSecond { get; private set; }
    public float DamageInterval { get; private set; }
    public float Duration { get; private set; }
    public void RefreshDeathAndDecayData()
    {
        int level=Math.Max(1,Level);
        LifeFractionPerSecond=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        // 5d2170 rearms BUdd with the constant 1.0; AUdd's effect setup
        // 5b71c0 also passes that constant, without reading DataB.
        DamageInterval=1f;
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        _targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_targets&TargetRules.Shapes)==0)
            _targets|=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Structure;
        _targets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshDeathAndDecayData();
    public override void OnLevelDown()=>RefreshDeathAndDecayData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override void OnEffect(UnitLegacy target,Vec2 point)=>DeathAndDecayAbilitySystem.OnEffect(this,target,point);
    internal void UpdateMembership()=>DeathAndDecayAbilitySystem.UpdateMembership(this);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        _remaining=_tickRemaining=0;if (_areaArt.Entity is { } areaArt) War3SpecialEffectSystem.Destroy(areaArt);_areaArt=default;
        foreach(var entry in _members.ToArray())Leave(entry.Key,entry.Value);
        _members.Clear();
    }

    internal static void Leave(UnitLegacy unit,RuntimeDeathDecayBuff buff)
    {if(unit.Abilities.Contains(buff))buff.RemoveRegion();}
    public override void OnRemove()
    { if(IsCasting)FinishChannel(true);base.OnRemove(); }
}

/// <summary>BUdd: shared per-target timer; overlapping regions retain the first source.</summary>

public sealed class RuntimeDeathDecayBuff : Buff
{
    readonly float fraction;
    readonly float initialDelay;
    public RuntimeDeathDecayBuff(float fraction, float initialDelay) { this.fraction = fraction; this.initialDelay = initialDelay; _positive = false; }
    internal float Fraction => fraction;
    public override string Name=>ObjectData?.GetString("Bufftip","Death and Decay")??"Death and Decay";
    public float InitialDelay=>initialDelay;
    public void AddRegion()=>DeathDecayBuffSystem.AddRegion(this);
    public void RemoveRegion()=>DeathDecayBuffSystem.RemoveRegion(this);
    protected override void OnBuffAdd()=>DeathDecayBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>DeathDecayBuffSystem.OnBuffRemove(this);
}
