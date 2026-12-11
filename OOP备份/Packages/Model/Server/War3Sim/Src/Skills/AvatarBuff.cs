using System;
using System.Linq;
namespace ET.OpenWC3;

// 天神下凡 Buff (对标 CBuffAvatar): 增量 +HP/+伤害/+护甲 + 魔免


public sealed class AvatarBuff : Buff
{
    public override string Name => "天神下凡";
    public override bool ShowsDurationBar => true;
    // CBuffAvatar +1d8/+330/+334: nonmagic, not auto-dispellable or stealable.
    public override bool AutoDispel=>false;
    public Action<UnitLegacy> MagicImmunityCleanup { get; init; }
    readonly float hp, dmg, armor;
    public AvatarBuff(float duration, float hpBonus, float dmgBonus, float armorBonus)
    {_magic=false; Duration = duration; Permanent = duration <= 0; hp = hpBonus; dmg = dmgBonus; armor = armorBonus; _spellStealable=false; }
    protected override void OnBuffAdd()
    {
        Owner.MaxLifeBonus += hp; Owner.Life += hp;          // 最大与当前生命均增加 hp（并非补满）
        Owner.DamageBonus += dmg; Owner.ArmorBonus += armor;
        Owner.AddState(StateModType.MagicImmune);            // 魔免 (对标 setMagicImmune(true))
        // 4bced0 -> 46e150(1): immunity entry removes both polarities,
        // regardless of AutoDispel, excluding aura and timed-life classes.
        if(MagicImmunityCleanup!=null)MagicImmunityCleanup(Owner);
        else foreach(var buff in Owner.Abilities.OfType<Buff>()
            .Where(buff=>buff.Magic&&!buff.Aura&&!buff.TimedLife).ToArray())
            if(Owner.Abilities.Contains(buff))Owner.RemoveAbility(buff);
        // 天神下凡模型切换: 注入 alternate 动画标签, 让山丘之王切换到 Avatar 形态模型/动作。
        if(!Owner.AnimationProperties.Contains("alternate"))
            Owner.AnimationProperties.Add("alternate");
        Owner.AnimationRequestVersion++;
    }
    protected override void OnBuffRemove()
    {
        Owner.MaxLifeBonus -= hp; Owner.Life = MathF.Min(Owner.Life, Owner.MaxLife);
        Owner.DamageBonus -= dmg; Owner.ArmorBonus -= armor;
        Owner.RemoveState(StateModType.MagicImmune);
        if(Owner.AnimationProperties.Contains("alternate"))
            Owner.AnimationProperties.Remove("alternate");
        Owner.AnimationRequestVersion++;
    }
}
