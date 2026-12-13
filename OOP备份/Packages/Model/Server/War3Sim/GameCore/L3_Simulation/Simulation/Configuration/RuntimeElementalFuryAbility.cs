using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityElementalFury（ANef）：暂时隐藏本体并创建 DataA 元素单位。</summary>


public sealed class RuntimeElementalFuryAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    UnitElementalFury State()=>Owner?.EcsUnit?.GetComponent<UnitElementalFury>();
    internal UnitElementalFury Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitElementalFury>()??u.AddComponent<UnitElementalFury>();}return s;}
    internal List<UnitLegacy> Elements=>Ensure()?.Elements;
    internal int ExpireTick => State()?.ExpireTick ?? 0;
    internal bool FuryActive => State()?.Active == true;
    internal bool Survivor => HasSurvivor;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public IReadOnlyList<string> ElementUnitRawcodes { get; private set; }=[];
    public float TransformationDuration { get; private set; }
    public string ElementBuffRawcode { get; private set; }="";
    public bool Active=>State()?.Active == true;

    public void RefreshElementalFuryData()
    {
        int level=Math.Max(1,Level);
        ElementUnitRawcodes=RuntimeAbilityNumbers.ReadString(
                ObjectData,"DataA",level)
            .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries
                |StringSplitOptions.TrimEntries)
            .Where(rawcode=>rawcode.Length>=4).Select(rawcode=>rawcode[..4])
            .Where(rawcode=>objects?.Get(rawcode)!=null)
            .ToArray();
        // 5b8b0b reads Dur (3f78b0), not the caster's HeroDur.
        TransformationDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        ElementBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(ElementBuffRawcode.Length>4)ElementBuffRawcode=ElementBuffRawcode[..4];
    }

    public override void OnLevelUp()=>RefreshElementalFuryData();
    public override void OnLevelDown()=>RefreshElementalFuryData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ElementalFuryAbilitySystem.OnEffect(this,target,point);


    internal bool HasSurvivor=>Elements.Any(unit=>unit?.Alive==true&&!unit.Removed);

    public override void OnDeath()
    {
        if(FuryActive)FinishTransformation(false,killOwner:false);
        base.OnDeath();
    }
    public override void OnRemove()
    {
        // CAbilityElementalFury +a4 (5a81a0) restores the source and retires
        // the outstanding missile; removal must not strand a hidden hero.
        if(FuryActive)FinishTransformation(HasSurvivor);
        base.OnRemove();
    }

    internal void FinishTransformation(bool reviveOwner,bool killOwner=true)
    {
        UnitElementalFury state=State();
        if(state==null||!state.Active)return;
        state.Active=false;
        UnitLegacy survivor=Elements.FirstOrDefault(unit=>unit?.Alive==true&&!unit.Removed);
        if(survivor!=null)Owner.Pos=survivor.Pos;
        foreach(UnitLegacy element in Elements.Where(unit=>unit?.Alive==true).ToArray())
            element.Death.Die(Owner);
        Elements.Clear();
        Owner.Capabilities=state.SavedCapabilities;
        Owner.Untargetable=state.SavedUntargetable;
        Owner.World?.SetUnitPathing(Owner,state.SavedPathing);
        Owner.RemoveState(StateModType.Invulnerable);
        if(!reviveOwner&&killOwner&&Owner.Alive)Owner.Death.Die(null);
    }
}
