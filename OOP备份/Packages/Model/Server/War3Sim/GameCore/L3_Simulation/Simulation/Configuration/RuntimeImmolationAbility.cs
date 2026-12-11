﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Immolation（AEim）：切换、激活耗蓝、按 DataB 每秒费率和 Dur 周期扣蓝并对合法目标应用
/// DataA 伤害与 BuffID。零伤害模板仍维持开关和 Buff，供 DotA JASS 消费。
/// </summary>


public sealed class RuntimeImmolationAbility : Ability
{
    readonly War3ObjectData _objects;
    readonly HashSet<ObjectDataBuff> _appliedBuffs=new();
    ObjectDataBuff _casterBuff;
    TargetFlags _allowedTargets;
    float _intervalRemaining;

    public RuntimeImmolationAbility(War3ObjectData objects)=>_objects=objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public bool Active { get; private set; }
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:Active?852178:852177;
    public override bool CheckCastOrder(int order)=>order==852177&&!Active||order==852178&&Active;
    public float DamagePerInterval { get; private set; }
    public float ManaDrainedPerSecond { get; private set; }
    public float ManaDrainedPerInterval=>ManaDrainedPerSecond*Interval;
    public float BufferManaRequired { get; private set; }
    public float Interval { get; private set; }=1f;
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshImmolationData()
    {
        int level=Math.Max(1,Level);
        DamagePerInterval=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        ManaDrainedPerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        BufferManaRequired=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        Interval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,1));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
            _allowedTargets|=TargetFlags.Alive;
        if((_allowedTargets&(TargetFlags.Vulnerable
                |TargetFlags.Invulnerable))==0)
            _allowedTargets|=TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshImmolationData();
    public override void OnLevelDown()
    {
        RefreshImmolationData();
        if(Level<=0)Deactivate();
    }

    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)
    {
        if(Active)
        {
            Deactivate();
            return false;
        }
        // This step pays Cost. Command admission (+370) checks Cost+DataC
        // earlier; direct trigger/queue calls are a separate entry path.
        if(Level<=0||IsDisabled||Owner?.Alive!=true||Owner.Silenced
            ||Owner.Mana<ManaCost)return false;
        Owner.Mana-=ManaCost;
        Active=true;
        _intervalRemaining=Interval;
        ApplyConfiguredBuff(Owner,0);
        return false;
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!Active)return;
        if(Level<=0||Owner?.Alive!=true)
        {
            Deactivate();
            return;
        }
        _intervalRemaining-=Math.Max(0,dt);
        int guard=0;
        while(_intervalRemaining<=World.TickSeconds*.5f&&Active&&guard++<8)
        {
            if(Owner.Mana<ManaDrainedPerInterval)
            {
                Deactivate();
                break;
            }
            Owner.Mana-=ManaDrainedPerInterval;
            ApplyInterval();
            _intervalRemaining+=Interval;
        }
    }

    public override void OnDeath()
    {
        Deactivate();
        base.OnDeath();
    }

    public override void OnRemove()=>Deactivate();

    public void Deactivate()
    {
        if(!Active&&_appliedBuffs.Count==0)return;
        Active=false;
        _intervalRemaining=0;
        foreach(ObjectDataBuff buff in new List<ObjectDataBuff>(_appliedBuffs))
            if(buff.Owner?.Abilities.Items.Contains(buff)==true)
                buff.Owner.Abilities.Remove(buff);
        _appliedBuffs.Clear();
        _casterBuff=null;
    }

    void ApplyInterval()
    {
        World world=Owner?.World;
        if(world==null)return;
        ApplyConfiguredBuff(Owner,0);
        var targets=world.RentUnitListForAura();
        try
        {
            world.CollectNearbyUnitsInWorldOrder(Owner.Pos,ConfiguredAreaOfEffect,targets);
            int count=0;
            for(int i=0;i<targets.Count;i++)
                if(IsLegalTarget(targets[i]))targets[count++]=targets[i];
            targets.RemoveRange(count,targets.Count-count);
            world.SortUnitsBySimulationId(targets);
            foreach(UnitLegacy target in targets)
            {
                if(DamagePerInterval>0)
                    target.TakeDamage(new DamageData
                    {
                        Source=Owner,
                        Amount=DamagePerInterval,
                        AttackType=AttackType.Spells,
                        // CBuffImmolation 60e9c0 -> +354=60e7d0 passes Fire.
                        DamageType=DamageType.Fire,
                    });
                ApplyConfiguredBuff(target,1);
                // 60e360 -> 417f20 uses the caster buff's SpecialArt on the
                // victim. BEia itself has no art; BEim.TargetArt stays on caster.
                if(_casterBuff!=null)
                    foreach(string art in _casterBuff.SpecialArts)
                        world.AddSpecialEffectTarget(art,target,
                            _casterBuff.SpecialAttachment,lifeSpan:Interval);
            }
        }
        finally{world.ReturnUnitListForAura(targets);}
    }

    bool IsLegalTarget(UnitLegacy target)
    {
        if(target?.Alive!=true||target.Removed
            ||Vec2.Dist(Owner.Pos,target.Pos)>ConfiguredAreaOfEffect)return false;
        if(ReferenceEquals(target,Owner))
            return (_allowedTargets&TargetFlags.Self)!=0;
        // 献祭是持续 AoE, 不能继承 CanBeTargetedBy 里的 ForceAttackIgnoreFaction:
        // 那个标志只服务于显式 A 指令的武器/目标选择。英雄一边攻击一边开着献祭时,
        // 该标志为真会让范围内友军也被判成合法目标并持续掉血。这里按技能自身的
        // 目标规则独立判一次阵营, 友军只有在物编显式允许 Ally 时才会被烧。
        bool ally=Owner.World?.AreAllied(Owner,target)??target.Team==Owner.Team;
        if(ally)
        {
            if((_allowedTargets&TargetFlags.Ally)==0)return false;
        }
        else if((_allowedTargets&TargetFlags.Enemy)==0)return false;
        return target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    }

    void ApplyConfiguredBuff(UnitLegacy target,int index)
    {
        if(_objects==null||target?.World==null||BuffRawcodes.Count==0)return;
        string rawcode=BuffRawcodes[Math.Clamp(index,0,BuffRawcodes.Count-1)];
        if(string.IsNullOrWhiteSpace(rawcode))return;
        foreach(var item in target.Abilities.Snapshot())
        {
            if(item is not ObjectDataBuff existing
                ||!existing.Rawcode.Equals(rawcode,StringComparison.OrdinalIgnoreCase)
                ||!ReferenceEquals(existing.SourceAbility,this))continue;
            // Keep the caster's attached model and animation alive across ticks.
            if(index==0){_casterBuff=existing;return;}
            target.Abilities.Remove(existing);
            _appliedBuffs.Remove(existing);
        }
        ObjectDataBuff buff=_objects.CreateBuff(rawcode,Math.Max(1,Level),
            Owner,this,Math.Max(Interval+World.TickSeconds,World.TickSeconds));
        if(buff==null)return;
        if(index==0){buff.Permanent=true;_casterBuff=buff;}
        target.Abilities.Add(buff);
        _appliedBuffs.Add(buff);
    }
}
