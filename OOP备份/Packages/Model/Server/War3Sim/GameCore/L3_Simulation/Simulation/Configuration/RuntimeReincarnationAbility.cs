using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityReincarnation（AOre）：死亡时扣蓝并在 DataA 秒后满状态复活。</summary>


public sealed class RuntimeReincarnationAbility : Ability
{
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public float ReincarnationDelay { get; private set; }
    // AIrc（重生十字章）按 DataB 恢复生命；AOre 忽略该字段，满生命复活。
    public float ReincarnationLife { get; private set; }
    public Action Triggered { get; set; }

    public void RefreshReincarnationData()
    {
        ReincarnationDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",Math.Max(1,Level),0));
        ReincarnationLife=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",Math.Max(1,Level),0));
    }
    public override void OnLevelUp()=>RefreshReincarnationData();
    public override void OnLevelDown()=>RefreshReincarnationData();
    // AIrc 的物品/直接技能挂载在物编里都是 CAbilityItemReincarnation；
    // SourceItem 只表示当前是否由物品栏装配，不能作为唯一判据。
    bool IsItemReincarnation => SourceItem!=null
        ||string.Equals(RuntimeAbilityNumbers.ResolveBaseCode(ObjectData),"AIrc",
            StringComparison.OrdinalIgnoreCase);
    bool HasPreferredAbilityReincarnation(UnitLegacy owner)
    {
        // 原版 470ca0 按 +280 优先级 2(AOre) → 3(AIrc) 分派。项目的 OnDeath
        // 是逆序，后装配的物品会先跑；物品让位给仍可触发的非物品重生，
        // 保持“第一次死亡消耗技能冷却、第二次才消耗十字章”的顺序。
        foreach(Ability ability in owner.Abilities)
            if(!ReferenceEquals(ability,this)
                &&ability is RuntimeReincarnationAbility other
                &&!other.IsItemReincarnation
                &&other.Level>=1&&!other.IsDisabled&&other.CdRemaining<=0
                &&owner.Mana>=other.ManaCost)
                return true;
        return false;
    }
    public override void OnDeath()
    {
        base.OnDeath();
        UnitLegacy owner=Owner;
        World world=owner?.World;
        if(world==null||owner.Removed||owner.IsIllusion||IsDisabled
            ||Level<1||CdRemaining>0||owner.Mana<ManaCost)return;
        // 4fc2b0 在启动前查询 470a40：已有 XOre 时直接放弃，不消耗物品。
        // AOre 也遵守同一生命周期，避免两个来源各建一个复活效果。
        // 多枚十字章是多个物品能力；只有第一枚能进入 Triggered，其余必须
        // 在这里返回，否则每枚都会执行 ConsumeItemCharge。
        if(owner.Death.RevivalPending)return;
        bool itemRevival=IsItemReincarnation;
        if(itemRevival&&HasPreferredAbilityReincarnation(owner))return;
        // 同一 death epoch 只能领取一次：多枚独立十字章各自挂一个能力，
        // 只有触发的那一枚能继续到 Triggered/ConsumeItemCharge。
        if(!owner.Death.TryClaimRevival())return;
        owner.Mana-=ManaCost;
        // Original 4fc4b0 starts positive cooldowns at death, before creating
        // the resurrection effect. Its independent timer also runs while dead.
        float cooldown=Math.Max(0,Cooldown);
        // 物编 AOre / AIrc / Apoi 实测 Cool1~4 = 240(恒定, 非零) -> 中性化行为不变。
        // 保留原有 `cooldown<=0` 判定: Cooldown 字段来自 RefreshLevelData 的物编读取,
        // 只有连它都没绑上时才落到这里的 Cool 字段。
        if(cooldown<=0)cooldown=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Cool",Math.Max(1,Level),0));
        CdRemaining=cooldown;
        // AIrc 复活后只恢复 DataB 点生命，魔法值与死亡时相同（原版物品说明
        // 与 4fc2b0 -> 4fadd0 的 effect+0x50/0x58 参数一致）；AOre 满生命/魔法。
        float manaAtDeath=Math.Clamp(owner.Mana,0,owner.MaxMana);
        Triggered?.Invoke();
        {}
        owner.Death.SuspendDecay(true);
        War3ReincarnationOps.Schedule(world,owner,ReincarnationDelay,
            itemRevival?Math.Max(1,ReincarnationLife):null,itemRevival?manaAtDeath:null);
    }
}


