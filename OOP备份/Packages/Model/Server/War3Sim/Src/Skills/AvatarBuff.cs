using System;
using System.Linq;
namespace ET.OpenWC3;



public sealed class AvatarBuff : Buff
{
    public override string Name => "天神下凡";
    public override bool ShowsDurationBar => true;
    // CBuffAvatar +1d8/+330/+334: nonmagic, not auto-dispellable or stealable.
    public override bool AutoDispel=>false;
    public Action<UnitLegacy> MagicImmunityCleanup { get; init; }
    internal readonly float hp, dmg, armor;
    protected override void OnBuffAdd()=>AvatarBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>AvatarBuffSystem.OnBuffRemove(this);
    public AvatarBuff(float duration, float hpBonus, float dmgBonus, float armorBonus)
    {_magic=false; Duration = duration; Permanent = duration <= 0; hp = hpBonus; dmg = dmgBonus; armor = armorBonus; _spellStealable=false; }


}
