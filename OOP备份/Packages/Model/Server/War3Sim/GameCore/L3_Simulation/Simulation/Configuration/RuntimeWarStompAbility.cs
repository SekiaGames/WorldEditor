﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>War Stomp（AOws）：以施法者为中心造成魔法伤害并施加普通/英雄时长眩晕。</summary>


public sealed class RuntimeWarStompAbility(War3ObjectData objects) : Ability
{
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

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        // 地面冲击波/凹陷特效(原版每释放一次播一圈地面 ring)。
        world.AddSpecialEffect(
            @"Abilities\Spells\Orc\WarStomp\WarStompCaster.mdx",
            Owner.Pos,lifeSpan:1.2f);
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        // ★ 地面凹陷: 原版战争践踏把施法者周围地面压出一圈浅坑。半径与上面的
        //   伤害/眩晕判定用**同一个** radius(物编Area), 保证视觉与判定一致。
        //   深度取 TerrainDeformationTrigger 默认值(原版硬编码在C++ 内部, 无物编字段)。
        if(radius>0)
            TerrainDeformationTrigger.Crater(world,Owner.Pos,radius);
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.Around(world,Owner.Pos,radius)
                    .Where(CanAffect)
                    .OrderBy(unit=>unit.SimulationId).ToArray())
        {
            if(Damage>0)candidate.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=Damage,
                AttackType=AttackType.Spells,
                // CAbilityStomp inherits ThunderClap's 0x42c getter 56d4c0 = 0x8000.
                DamageType=DamageType.Sonic,
            });
            float duration=candidate.UsesHeroSpellRules?HeroDuration:NormalDuration;
            // 致命伤害已完成 OnDeath 清理，不能再向尸体补挂眩晕。
            if(!candidate.Alive||duration<=0)continue;
            StunBuff existing=candidate.Abilities.OfType<StunBuff>()
                .FirstOrDefault(buff=>buff.NativeClassId=="BPSE");
            if(existing!=null)
            {
                existing.Caster=Owner;existing.SourceAbility=this;
                existing.RefreshDuration(duration);
                continue;
            }
            // CAbilityStomp +430=561D10 queries 511F10 (BPSE), not BSTN.
            var stun=new StunBuff(duration){NativeClassId="BPSE"};
            BuffTypeData data=objects?.GetBuff(StunBuffRawcode);
            if(data!=null)stun.BindBuffObjectData(StunBuffRawcode,data,
                Math.Max(1,Level),Owner,this);
            else stun.BindObjectData(StunBuffRawcode,ObjectData,
                Math.Max(1,Level));
            stun.Duration=duration;
            candidate.AddAbility(stun);
        }
    }
}
