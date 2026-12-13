using System;
using ET.OpenWC3.Game;
namespace ET.OpenWC3;



public sealed class DevotionAuraBuff(float armorBonus) : AuraBuff
{
    float Applied
    {
        get => LegacyAuraBuffSystem.DevotionApplied(this);
        set => LegacyAuraBuffSystem.SetDevotionApplied(this, value);
    }
    internal float Remaining
    {
        get => LegacyAuraBuffSystem.DevotionRemaining(this);
        set => LegacyAuraBuffSystem.SetDevotionRemaining(this, value);
    }
    public float ArmorBonus=>armorBonus;
    public override string Name => "虔诚";

    // 6f4bc290: buff still attaches to illusions, but the armor contribution
    // is zero when IllusionsGetDefenseBonus is disabled.
    float ComputeContribution()
    {
        var config=Owner?.World?.GameplayConfig;
        if(Owner!=null&&Owner.IsIllusion&&config!=null
            &&!config.Value.IllusionsGetDefenseBonus)return 0;
        return armorBonus;
    }

    protected override void OnBuffAdd()
    {
        Applied=ComputeContribution();
        Owner.Stats.AddNonStack("Devotion", Applied, 0, this);
    }
    protected override void OnBuffRemove()
    {
        Owner.Stats.RemoveNonStack("Devotion", this);
        Applied=0;
    }

    public void RefreshParameters(float armor)
    {
        Owner.Stats.RemoveNonStack("Devotion", this);
        armorBonus=armor;
        Applied=ComputeContribution();
        Owner.Stats.AddNonStack("Devotion", Applied, 0, this);
    }

    // 514410 merge: weaker input rejected without refreshing lifetime;
    // equal refreshes the 4s window; stronger refreshes and rebuilds.
    public bool RefreshFrom(DevotionAura aura,int level)
    {
        const float epsilon=.001f; // DAT_6FB59398, native 514410.
        float incoming=aura.ArmorBonus;
        if(incoming<armorBonus&&MathF.Abs(incoming-armorBonus)>=epsilon)return false;
        Remaining=4;
        Source=aura.Owner;Caster=aura.Owner;SourceAura=aura;SourceAbility=aura;AuraLevel=level;
        if(incoming>armorBonus&&MathF.Abs(incoming-armorBonus)>=epsilon)
            RefreshParameters(incoming);
        return true;
    }

}
