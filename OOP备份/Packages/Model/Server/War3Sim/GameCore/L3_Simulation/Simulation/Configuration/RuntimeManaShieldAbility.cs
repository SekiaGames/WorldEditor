﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Mana Shield（ANms）：切换型护盾，以 DataA 伤害/法力效率吸收 DataB 比例终伤。</summary>


public sealed class RuntimeManaShieldAbility(War3ObjectData objects) : Ability
{

    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float DamagePerMana { get; private set; }
    public float DamageAbsorbedFactor { get; private set; }
    public string ShieldBuffRawcode { get; private set; }="";
    public bool Active=>Owner!=null&&War3UnitBridge.FindManaShield(Owner)!=null;
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:Active?852590:852589;
    public override bool CheckCastOrder(int order)=>order==852589&&!Active||order==852590&&Active;

    public override bool CheckCanUse(UnitLegacy target,Vec2 point) => Active
        ? Owner.Alive&&!Owner.IsIllusion&&!IsDisabled&&target==null
        : base.CheckCanUse(target,point);
    public override bool CheckCanUse(UnitLegacy target,Vec2 point,int orderId) => orderId==852590
        ? CheckCastOrder(orderId)&&CheckCanUse(target,point)
        : base.CheckCanUse(target,point);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point,int orderId)
    {
        if(orderId!=852590)return true;
        if(CheckCanUse(target,point,orderId))Deactivate();
        return false; // 3e0e30 skips the ordinary cast predicate for this direction.
    }
    void Deactivate()
    {
        if(Owner==null)return;
        War3UnitBridge.RemoveManaShield(Owner);
        foreach(AbilityDisplayBuff old in Owner.Abilities
                    .OfType<AbilityDisplayBuff>()
                    .Where(buff=>ReferenceEquals(buff.SourceAbility,this)).ToArray())
            Owner.RemoveAbility(old);
    }

    public void RefreshManaShieldData()
    {
        int level=Math.Max(1,Level);
        DamagePerMana=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        DamageAbsorbedFactor=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0),0,1);
        ShieldBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level).SplitConfig(',',
            StringSplitOptions.RemoveEmptyEntries
            |StringSplitOptions.TrimEntries).FirstOrDefault()??"";
        if(ShieldBuffRawcode.Length>4)
            ShieldBuffRawcode=ShieldBuffRawcode[..4];
        if(Active&&War3UnitBridge.FindManaShield(Owner) is{ } shield)
        {
            shield.DamagePerMana=DamagePerMana;
            shield.DamageAbsorbedFactor=DamageAbsorbedFactor;
        }
    }

    public override void OnLevelUp()=>RefreshManaShieldData();
    public override void OnLevelDown()=>RefreshManaShieldData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Active)
        {
            Deactivate();
            return;
        }
        float duration=Owner.UsesHeroSpellRules
            ?RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",Math.Max(1,Level),0)
            :RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",Math.Max(1,Level),0);
        War3UnitBridge.ApplyManaShield(Owner,DamagePerMana,DamageAbsorbedFactor,duration);
        var display=new AbilityDisplayBuff(true);
        BuffTypeData data=objects?.GetBuff(ShieldBuffRawcode);
        if(data!=null)display.BindBuffObjectData(ShieldBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else
        {
            display.BindObjectData(ShieldBuffRawcode,ObjectData,Math.Max(1,Level));
            display.SourceAbility=this;
        }
        display.Duration=duration;display.Permanent=duration<=0;
        Owner.AddAbility(display);
    }
    public override void OnRemove()=>Deactivate();

    // Buff 到期 / 被驱散后复位能力侧激活态。原版 CBuffManaShield 与
    // CAbilityManaShield 的开关是同一份状态; 不复位会让命令卡停在
    // "关闭护盾"而实际已经没有任何护盾。

}



