﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// 流星雨（ANme / Meteor Rain）原版语义复刻。
/// 对标原版：引导期内周期性产生"波"，每波召唤若干颗流星；每颗流星在目标区域内
/// 随机落点、各自有错时的下落延迟，落地后在"小范围"内结算伤害（建筑按系数减伤，
/// 单波总伤害受上限约束）。因此单位可在两波/两颗流星之间走位躲避。
/// 字段映射遵循原版物编：DataA=每波流星数, DataB=每目标伤害, DataC=波数,
/// DataD=建筑减伤系数, DataE=每秒伤害(本技能未用), DataF=单波伤害上限, Cast=波间隔。
/// </summary>


public sealed class RuntimeMeteorRainAbility(War3ObjectData objects) : Ability
{
    // 单颗流星落地后的爆炸半径（小范围，区别于"流星可落点"的大目标区）。
    const float MeteorImpactRadius=90f;
    // 每颗流星从召唤到落地的随机下落延迟（错时，复刻原版"陆续砸下"）。
    const float MeteorMinDelay=.35f, MeteorMaxDelay=1.1f;
    const float MeteorWaveDuration=MeteorMaxDelay+.2f;

    TargetFlags _allowedTargets;
    IReadOnlyList<string> _runtimePreloadArts=Array.Empty<string>();
    Vec2 _targetPoint;
    float _phaseRemaining;
    int _completedWaves;
    /// <summary>★ D-14: 当前波剩余的可造成伤害配额(DataF 单波上限, 跨流星共享)。</summary>
    float _waveDamageBudget=float.MaxValue;
    bool _waitingForDamage;
    readonly List<PendingMeteor> _pendingMeteors=new();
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
    public int CompletedWaves=>_completedWaves;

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

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(WaveCount<=0)return;
        _targetPoint=point;
        _completedWaves=0;
        _waitingForDamage=false;
        _pendingMeteors.Clear();
        _phaseRemaining=WaveDelay;
        Owner.Flags|=UnitFlags.Channeling;
        // 引导期持续地面焦灼视觉 (UnitData AreaEffectArt 若有)
        string areaArt=AreaEffectArts.FirstOrDefault(a=>!string.IsNullOrWhiteSpace(a));
        if(!string.IsNullOrWhiteSpace(areaArt)&&Owner.World!=null)
            Owner.World.AddSpecialEffect(areaArt,_targetPoint,
                lifeSpan:Math.Max(0,ExpectedChannelDuration));
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        ResolveMeteors(dt);
        _phaseRemaining-=Math.Max(0,dt);
        int phaseGuard=0;
        while(_phaseRemaining<=0&&IsChanneling&&phaseGuard++<4)
        {
            if(_waitingForDamage)
            {
                _completedWaves++;
                _waitingForDamage=false;
                if(_completedWaves>=WaveCount)
                {
                    // 等最后一波所有流星落地后再结束引导
                    if(_pendingMeteors.Count==0){FinishChannel(interrupted:false);return;}
                    _phaseRemaining+=.25f;
                }
                else _phaseRemaining+=WaveDelay;
            }
            else
            {
                SpawnMeteorWave();
                _waitingForDamage=true;
                _phaseRemaining+=MeteorWaveDuration;
            }
        }
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        _phaseRemaining=0;
        _waitingForDamage=false;
        _pendingMeteors.Clear();
    }

    // 每波在目标区域内随机落点召唤若干颗流星，各自带错时的下落延迟。
    void SpawnMeteorWave()
    {
        World world=Owner?.World;
        if(world==null||MeteorCount<=0||string.IsNullOrWhiteSpace(MeteorEffectArt))
            return;
        // ★ D-14: 新波开始时重置"单波累计伤害配额"。DataF 约束的是单波内所有
        //   流星的总伤, 配额在多颗流星之间共享(见 ApplyMeteorDamage)。
        _waveDamageBudget=MaximumDamagePerWave>0?MaximumDamagePerWave:float.MaxValue;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        for(int index=0;index<MeteorCount;index++)
        {
            float angle=world.Rng.NextSingle()*MathF.PI*2f;
            float distance=world.Rng.NextSingle()*radius;
            Vec2 position=_targetPoint
                +new Vec2(MathF.Cos(angle),MathF.Sin(angle))*distance;
            float delay=MeteorMinDelay+world.Rng.NextSingle()*(MeteorMaxDelay-MeteorMinDelay);
            _pendingMeteors.Add(new PendingMeteor(position,delay));
        }
    }

    // 推进每颗流星的计时；到点的流星落地结算（小范围伤害 + 落点视觉）。
    void ResolveMeteors(float dt)
    {
        if(_pendingMeteors.Count==0)return;
        World world=Owner?.World;
        if(world==null)return;
        for(int index=_pendingMeteors.Count-1;index>=0;index--)
        {
            PendingMeteor meteor=_pendingMeteors[index];
            meteor.Timer-=dt;
            if(meteor.Timer>0){_pendingMeteors[index]=meteor;continue;}
            _pendingMeteors.RemoveAt(index);
            if(!string.IsNullOrWhiteSpace(MeteorEffectArt))
                world.AddSpecialEffect(MeteorEffectArt,meteor.Position,lifeSpan:1.2f);
            ApplyMeteorDamage(world,meteor.Position);
        }
    }

    void ApplyMeteorDamage(World world,Vec2 position)
    {
        if(world==null||DamagePerTarget<=0)return;
        UnitLegacy[] targets=RuntimeSpatialUnitQuery.Around(world,position,MeteorImpactRadius)
            .Where(candidate=>candidate.Alive&&!candidate.Removed
                &&candidate.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
                &&Vec2.Dist(position,candidate.Pos)<=MeteorImpactRadius)
            .OrderBy(candidate=>candidate.SimulationId)
            .ToArray();
        if(targets.Length==0)return;
        float damage=DamagePerTarget;
        // ★ D-14 口径纠错: DataF(MaximumDamagePerWave)约束的是**单波内多颗流星的
        //   累计总伤**, 不是单颗。旧实现把上限放在 ApplyMeteorDamage(单颗)里,
        //   于是每一颗流星各自享有一份完整上限 —— N 颗流星实际打出了 N 倍上限,
        //   上限形同虚设。
        //   现在按"单波累计"结算: 本波剩余配额(_waveDamageBudget)在多颗流星间
        //   共享, 用尽后本波后续流星不再造成伤害。
        if(MaximumDamagePerWave>0)
        {
            // 单颗也不能超过本波剩余配额。
            damage=Math.Min(damage,_waveDamageBudget);
            if(damage<=0)return;
        }
        foreach(UnitLegacy damageTarget in targets)
        {
            float configuredDamage=damageTarget.IsBuilding
                ?damage*BuildingReduction:damage;
            float dealt=damageTarget.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=configuredDamage,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Magic,
            });
            if(MaximumDamagePerWave>0)
                _waveDamageBudget=Math.Max(0,_waveDamageBudget-configuredDamage);
            {}
        }
    }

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

    struct PendingMeteor(Vec2 Position,float Timer)
    {
        public Vec2 Position=Position;
        public float Timer=Timer;
    }
}
