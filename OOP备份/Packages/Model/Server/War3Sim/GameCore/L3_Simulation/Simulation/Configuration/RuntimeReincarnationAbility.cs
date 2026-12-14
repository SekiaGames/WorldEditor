using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityReincarnation（AOre）：死亡时扣蓝并在 DataA 秒后满状态复活。</summary>


public sealed class RuntimeReincarnationAbility : Ability
{

    public float ReincarnationDelay=>Math.Max(0,GetLevelFloat("DataA",0,0));
    // AIrc（重生十字章）按 DataB 恢复生命；AOre 忽略该字段，满生命复活。
    public float ReincarnationLife=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public Action Triggered { get; set; }

    // AIrc 的物品/直接技能挂载在物编里都是 CAbilityItemReincarnation；
    // SourceItem 只表示当前是否由物品栏装配，不能作为唯一判据。
    internal bool IsItemReincarnation => SourceItem!=null
        ||string.Equals(RuntimeAbilityNumbers.ResolveBaseCode(ObjectData),"AIrc",
            StringComparison.OrdinalIgnoreCase);
    internal bool HasPreferredAbilityReincarnation(UnitLegacy owner)
    {
        foreach(Ability ability in owner.Abilities)
            if(!ReferenceEquals(ability,this)
                &&ability is RuntimeReincarnationAbility other
                &&!other.IsItemReincarnation
                &&other.Level>=1&&!other.IsDisabled&&other.CdRemaining<=0
                &&owner.Mana>=other.ManaCost)
                return true;
        return false;
    }

}


