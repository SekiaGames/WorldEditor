﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

public enum RuntimeOrbKind { Fire,Corruption,Poison }

/// <summary>AIfb/AIcb/AIpb: stock shop-orb damage, air projectile, and hit effect.</summary>


public sealed class RuntimeOrbAttackAbility(War3ObjectData objects,RuntimeOrbKind kind) : RuntimeItemOrbAbility
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float EffectAmount
    {
        get
        {
            int level=Math.Max(1,Level);
            return kind switch
            {
                RuntimeOrbKind.Corruption=>Math.Max(0,GetLevelFloat("DataB",0,0)),
                RuntimeOrbKind.Fire when ObjectData is War3TypeData data=>
                    Math.Max(0,data.GetFloat($"Data1{level}",level,0,12f)),
                _=>0,
            };
        }
    }
    public float EffectDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float EffectArea=>Math.Max(0,GetLevelFloat("Area",0,0));

    internal void SyncOrbDamage()=>RefreshDamageBonus();

    public override void OnAdd(){
        SyncOrbDamage();
    }
    public override void OnLevelUp()=>SyncOrbDamage();
    public override void OnLevelDown()=>SyncOrbDamage();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    protected override void ApplyOrbHit(UnitLegacy source,UnitLegacy target,float dealt)
    {
        if(dealt<=0||target?.Alive!=true||source?.World==null)return;
        if(kind==RuntimeOrbKind.Fire&&EffectAmount>0&&EffectArea>0)
        {
            // 池化版(报告 B11) + 去掉多余的 .ToArray()。法球**每次命中**都会走到
            // 这里, 是战斗期最频繁的分配点之一。
            List<UnitLegacy> nearby=source.World.RentEnemiesInRange(source,target.Pos,EffectArea);
            try
            {
                for(int i=0;i<nearby.Count;i++)
                {
                    UnitLegacy unit=nearby[i];
                    if(unit==target||!unit.Alive)continue;
                    unit.TakeDamage(new DamageData
                    {
                        Source=source,Amount=EffectAmount,
                        AttackType=AttackType.Spells,DamageType=DamageType.Magic,
                        WeaponSound=WeaponSound.Whoknows,
                    });
                }
            }
            finally{source.World.ReturnEnemiesInRange(nearby);}
        }
        else if(kind==RuntimeOrbKind.Corruption&&EffectAmount>0&&EffectDuration>0)
        {
            foreach(RuntimeCorruptionOrbBuff old in target.Abilities
                        .OfType<RuntimeCorruptionOrbBuff>().ToArray())
                target.RemoveAbility(old);
            var buff=new RuntimeCorruptionOrbBuff(EffectAmount);
            string buffId=GetLevelString("BuffID",0).SplitConfig(',',StringSplitOptions.RemoveEmptyEntries
                    |StringSplitOptions.TrimEntries).FirstOrDefault()??"";
            BuffTypeData data=objects?.GetBuff(buffId);
            if(data!=null)buff.BindBuffObjectData(buffId,data,Math.Max(1,Level),source,this);
            else buff.BindObjectData(buffId,ObjectData,Math.Max(1,Level));
            buff.Caster=source;buff.SourceAbility=this;
            buff.Duration=EffectDuration;
            target.AddAbility(buff);
        }
    }
}



sealed class RuntimeCorruptionOrbBuff : Buff
{
    readonly float armorReduction;
    public RuntimeCorruptionOrbBuff(float armorReduction) { this.armorReduction = armorReduction; _positive = false; }
    internal float InitialArmorReduction=>armorReduction;
    public override string Name=>ObjectData?.GetString("Bufftip","Corruption")??"Corruption";
    protected override void OnBuffAdd()=>CorruptionOrbBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>CorruptionOrbBuffSystem.OnBuffRemove(this);
}
