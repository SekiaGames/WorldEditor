using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityResurrection (AHre): revives nearby allied, non-hero corpses. Unlike
/// Animate Dead, ownership is not transferred and the revived units receive no
/// invulnerability or timed life. Shares the corpse filter 4d21f0/revive 6f4c8fa0
/// with AUan; only the sorter 6f4cc080 (own corpses first) is AHre-specific.
/// </summary>


public sealed class RuntimeResurrectionAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int MaximumCorpses { get; private set; }
    protected override bool SpawnTargetArtsOnCast=>false;

    public void RefreshResurrectionData()
    {
        int level=Math.Max(1,Level);
        // 物编 AHre / AUcs 实测 DataA=6 / 75(可复活尸体数上限, 非零)
        // -> 计数语义中性值 1 行为不变。计数不用 0: 0 会让 OnEffect 里的
        // Take(MaximumCorpses) 直接空转, 技能彻底无效果且比"复活 1 具"更难归因。
        MaximumCorpses=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,1));
    }

    public override void OnLevelUp()=>RefreshResurrectionData();
    public override void OnLevelDown()=>RefreshResurrectionData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target==null&&Owner?.World!=null&&CountEligibleCorpses()>0;

    public int CountEligibleCorpses()=>EligibleCorpses().Take(MaximumCorpses).Count();

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        UnitLegacy owner=Owner;
        if(owner?.World==null||MaximumCorpses<=0)return;
        foreach(UnitLegacy corpse in EligibleCorpses().Take(MaximumCorpses).ToArray())
            ReviveCorpse(owner,corpse);
    }

    void ReviveCorpse(UnitLegacy owner,UnitLegacy corpse)
    {
        if(corpse.CorpseCarrier is UnitLegacy carrier
            &&carrier.GetAbility<RuntimeMeatCargoAbility>()
                ?.ReleaseForRevival(corpse)!=true)return;
        // Shared 4c8fa0 calls the position slot while still dead, before 677ef0.
        owner.World.ResolveUnitPositionBeforeRevive(corpse);
        corpse.Flags&=~UnitFlags.Dead;
        corpse.ResetDeathState();
        corpse.Life=corpse.MaxLife;
        // 6f4c8fa0 calls 67cec0 for the corpse type's initial mana, not max mana.
        corpse.Mana=Math.Clamp(corpse.Health.InitialMana,0,corpse.MaxMana);
        owner.World.RestoreUnitSpatialAfterRevive(corpse);
        foreach(string art in TargetArts)
            SpawnAttachedArt(art,corpse,TargetAttachments,ObjectDataArtLifeSpan);
        EventBus.Fire(owner.World, new EventContext
        {
            Event=GameEvent.UnitRevived,Source=owner,Target=corpse,
            TriggerUnit=corpse,TriggerPlayerId=corpse.PlayerId
        });
    }

    IEnumerable<UnitLegacy> EligibleCorpses()
    {
        UnitLegacy owner=Owner;
        if(owner?.World==null||MaximumCorpses<=0)return Enumerable.Empty<UnitLegacy>();
        return RuntimeSpatialUnitQuery.CorpsesAround(owner.World,owner.Pos,Math.Max(0,ConfiguredAreaOfEffect)).Where(unit=>IsEligibleCorpse(owner,unit))
            // 6f4cc080 (AHre-only): own corpses before allied ones, then the
            // shared 49db70 keys. Alliance comes from the object-data targs
            // through 654a10, not a hardcoded allied check.
            .OrderBy(unit=>unit.PlayerId!=owner.PlayerId)
            .ThenByDescending(unit=>Math.Clamp(unit.TypeLevel,0,
                owner.World.GameplayConfigOrNull?.MaxUnitLevel??20))
            .ThenBy(unit=>unit.CorpseCarrier!=null)
            .ThenBy(unit=>SquaredDistance(owner.Pos,CorpsePoint(unit)))
            .ThenByDescending(unit=>unit.SimulationId);
    }

    bool IsEligibleCorpse(UnitLegacy owner,UnitLegacy unit)
    {
        // 4d21f0 -> 691240 uses +5c bit100 as soon as death is committed.
        // Death-animation completion/corpse bit200 is not an admission gate.
        if(unit.Removed||unit.IsIllusion||unit.Alive||unit.Death.RevivalForbidden)return false;
        // 4d21f0 rejects by rawcode: uppercase first letter ('A'..'Z') is the
        // hero-class heuristic, not an IsHero check.
        if(unit.TypeId.Length>0&&unit.TypeId[0]>='A'&&unit.TypeId[0]<='Z')return false;
        if(unit.IsBuilding)return false;
        if(unit.CorpseCarrier!=null
            &&(!unit.CorpseCarrier.Alive||unit.CorpseCarrier.Removed
                ||!RuntimeMeatCargoAbility.Accessible(unit,owner)
                ||unit.CorpseCarrier.GetAbility<RuntimeMeatCargoAbility>()
                    ?.Corpses.Contains(unit)!=true))return false;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        if(SquaredDistance(owner.Pos,CorpsePoint(unit))>radius*radius)return false;
        return !HasConfiguredTargets
            ||unit.CanBeTargetedBy(owner,ConfiguredTargets|TargetFlags.Dead,
                ignoreLifeState:true,useHeroSpellRules:true);
    }

    static Vec2 CorpsePoint(UnitLegacy unit)=>unit.CorpseCarrier?.Pos??unit.Pos;

    static float SquaredDistance(Vec2 a,Vec2 b)
    {
        float dx=ET.StandalonePathing.Core.NativeSoftFloat.Add(a.X,-b.X);
        float dy=ET.StandalonePathing.Core.NativeSoftFloat.Add(a.Y,-b.Y);
        return ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dx,dx),
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dy,dy));
    }
}
