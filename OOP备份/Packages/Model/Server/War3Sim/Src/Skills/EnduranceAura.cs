using System.Collections.Generic;
namespace ET.OpenWC3;

public sealed class EnduranceAura : AuraAbility
{
    public override string Name => "耐久光环";

    public EnduranceAura()
    {
        OrderId = "enduranceaura";
        Learnable = true;
        MaxLevel = 3;
        Level = 0;
        AffectsAllies = true;
        Radius = 900f;
    }

    public override void OnTick(float dt)
    {
        if(IsDisabled)return;
        Radius = GetLevelFloat("Area", 0, 0f);
        base.OnTick(dt);
    }

    protected override bool CanAffect(UnitLegacy target)
    {
        if(target==null||target.Removed||!CanAffectExotic(target,Owner.World))return false;
        return target.CanBeTargetedBy(Owner,ConfiguredTargets|TargetFlags.Alive,useHeroSpellRules:true);
    }

    string BuffRawcode=>GetLevelString("BuffID",fallback:"BOae");

    protected override AuraBuff FindExistingBuff(UnitLegacy target)
    {
        IReadOnlyList<Ability> abilities=target.Abilities.Items;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i] is EnduranceAuraBuff buff&&buff.Rawcode==BuffRawcode)
                return buff;
        return null;
    }

    protected override bool RefreshExistingBuff(AuraBuff buff,int level)
    {
        ((EnduranceAuraBuff)buff).RefreshFrom(this,level,
            GetLevelFloat("Data",1),GetLevelFloat("Data",2));
        return true;
    }
}
