using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Aast / CAbilityAncestralSpirit: revives one owned, dead non-hero tauren;
/// DataA/B restore life/mana fractions.
///
/// RTTI 6fb92e60 places the native class under CAbilityClosestTargetSpell: the
/// command button carries no widget target (vtable 0x30c getter 6f3dbff0 =>
/// 0x200001, the same "no target" bits as Avatar/Wind Walk), the order handler
/// 6f3df6e0 resolves the ability's own order 0xd020a through the 0x458 search
/// 6f3ef230, and the cast entry 6f406650 searches again with comparison mode 0.
/// Aast overrides the 0x450 comparator with 4a55f0 (unit level first, then the
/// shared 6f3e4920 closest-distance rule) and the 0x3f0 extra admission with
/// 4a1910 (own non-hero tauren corpse + supply). Only Rng1=350 bounds the
/// search: the player never picks the corpse.
/// </summary>


public sealed class RuntimeAncestralSpiritAbility : Ability
{
    public RuntimeAncestralSpiritAbility() => OrderId = "ancestralspirit";
    public override string Name => ObjectData?.GetString("Name", Rawcode) ?? Rawcode;
    public override AbilityTargetMode TargetMode => AbilityTargetMode.None;
    public override bool CheckConfiguredTarget(UnitLegacy target)
    {
        if(target==null||target.Alive||!HasConfiguredTargets)return base.CheckConfiguredTarget(target);
        return (ConfiguredTargets&TargetFlags.Dead)!=0
            &&target.CanBeTargetedBy(Owner,ConfiguredTargets,ignoreLifeState:true,useHeroSpellRules:true);
    }
    // Shared 691240 derives "dead" from +5c bit100; Aast's 4a1910 adds the
    // ownership/hero/Tauren/carrier rules and the supply query. Resurrection's
    // bit1000 gate and corpse-animation phase do not apply.
    public bool CanRevive(UnitLegacy target)=>Owner!=null&&target!=null&&!target.Removed
        &&target.CorpseCarrier==null&&!target.Alive
        &&!target.IsIllusion&&!target.IsHero&&!target.IsBuilding&&target.PlayerId==Owner.PlayerId
        &&target.Is(Classification.Tauren)&&CheckConfiguredTarget(target);
    internal UnitLegacy ChooseCorpse()
    {
        if(Owner?.World==null)return null;
        return RuntimeSpatialUnitQuery.InCastRange(Owner,CastRange)
            .Where(unit=>Owner.DistanceTo(unit)<=CastRange
                &&CanRevive(unit))
            // 4a55f0 ranks unit level first; on equal levels the shared 3e4920
            // comparator selects the closest candidate (40a020 -> 3e4920).
            .OrderByDescending(unit=>unit.TypeLevel)
            .ThenBy(unit=>Owner.DistanceTo(unit))
            .ThenBy(unit=>unit.SimulationId)
            .FirstOrDefault();
    }
    // Targetless admission: the ability must be able to find a corpse itself.
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target==null?ChooseCorpse()!=null:CanRevive(target);
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>base.CheckCanUse(target,point)
        &&(target!=null?CanRevive(target)
            :ChooseCorpse()!=null);
    public override UnitLegacy ResolveCastApproachTarget(UnitLegacy target,Vec2 point)=>target??ChooseCorpse();
    // 6f3df6e0 resolves the corpse at order time and reports 0xdd when the
    // range search found nothing, so the JASS order must fail up front.
    public bool AllowsImmediateOrder(int orderId)
        =>CheckCanUse(null,Owner?.Pos??default,orderId);
    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {
        target=ChooseCorpse();
        point=target?.Pos??Owner.Pos;
        return target!=null;
    }
    public override void OnEffect(UnitLegacy target, Vec2 point)=>AncestralSpiritAbilitySystem.OnEffect(this,target,point);

}