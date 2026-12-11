﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>
/// Engineering Upgrade（ANeg）：逐级应用移动速度、攻击力，并按 DataC-F 的
/// old,new 对替换技能；降级/移除时逆序恢复。
/// </summary>

public sealed class RuntimeEngineeringUpgradeAbility(War3ObjectData objects)
    : Ability
{
    float _appliedMove;
    float _appliedDamage;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float MoveSpeedFactor { get; private set; }
    public float DamageBonus { get; private set; }

    public void RefreshEngineeringUpgradeData()
    {
        int level=Math.Max(1,Level);
        MoveSpeedFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0);
        // 5628f0 converts DataB through 052f30 before updating the attack stat.
        DamageBonus=ET.StandalonePathing.Core.NativeSoftFloat.Truncate(
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        RefreshAppliedStats();
    }

    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public override void OnAdd()
    {
        RefreshAppliedStats();
        for(int level=1;level<=Level;level++)ApplyPairs(level,false);
    }
    public override void OnSpawn()=>RefreshAppliedStats();
    public override void OnLevelUp()
    {
        RefreshEngineeringUpgradeData();
        ApplyPairs(Level,false);
    }
    public override void OnLevelDown()
    {
        ApplyPairs(Level+1,true);
        RefreshEngineeringUpgradeData();
    }
    public override void OnRemove()
    {
        for(int level=Level;level>=1;level--)ApplyPairs(level,true);
        Owner.SpeedBonus-=_appliedMove;
        Owner.DamageBonus-=_appliedDamage;
        _appliedMove=0;
        _appliedDamage=0;
    }

    void RefreshAppliedStats()
    {
        if(Owner==null)return;
        Owner.SpeedBonus-=_appliedMove;
        Owner.DamageBonus-=_appliedDamage;
        var config=Owner.World?.GameplayConfig??War3GameplayConfig.Default;
        _appliedMove=Level>0&&(!Owner.IsIllusion||config.IllusionsGetMoveSpeedBonus)
            ?Owner.MoveSpeedBase*MoveSpeedFactor:0;
        _appliedDamage=Level>0&&(!Owner.IsIllusion||config.IllusionsGetAttackBonus)
            ?DamageBonus:0;
        Owner.SpeedBonus+=_appliedMove;
        Owner.DamageBonus+=_appliedDamage;
    }

    IReadOnlyList<(string OldId,string NewId)> ReadPairs(int level)
    {
        var pairs=new List<(string,string)>();
        foreach(string field in new[]{"DataC","DataD","DataE","DataF"})
        {
            var ids=RuntimeAbilityNumbers.ReadString(
                    ObjectData,field,level).SplitConfig(',',
                    StringSplitOptions.RemoveEmptyEntries
                    |StringSplitOptions.TrimEntries);
            if(ids.Length>=2&&ids[0].Length>=4&&ids[1].Length>=4)
                pairs.Add((ids[0][..4],ids[1][..4]));
        }
        return pairs;
    }

    // A form can mount a type-owned ability after Engineering was learned.
    // Replay the active substitution chain without touching unrelated skills.
    internal string ResolveUpgradeId(string rawcode)
    {
        for(int level=1;level<=Level;level++)
            foreach(var pair in ReadPairs(level))
                if(rawcode.Equals(pair.OldId,StringComparison.OrdinalIgnoreCase))rawcode=pair.NewId;
        return rawcode;
    }

    void ApplyPairs(int level,bool reverse)
    {
        if(Owner==null)return;
        foreach((string oldId,string newId) in ReadPairs(level))
            ReplaceAbility(reverse?newId:oldId,reverse?oldId:newId);
    }

    void ReplaceAbility(string fromId,string toId)
    {
        Ability oldAbility=Owner.Abilities.Get(fromId);
        if(oldAbility==null||oldAbility is Buff||toId.Equals(Rawcode,
               StringComparison.OrdinalIgnoreCase))return;
        AbilityTypeData data=objects?.GetAbility(toId);
        if(data==null)return;
        // 5613a0 calls +a8 on the same ability; 4124e0 changes its rawcode
        // and data pointers without deleting the cooldown/channel owner.
        oldAbility.Rawcode=toId;
        oldAbility.RefreshRuntimeObjectData(data);
    }
}
