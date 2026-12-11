using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityElementalFury（ANef）：暂时隐藏本体并创建 DataA 元素单位。</summary>


public sealed class RuntimeElementalFuryAbility(War3ObjectData objects) : Ability
{
    UnitElementalFury State()=>Owner?.EcsUnit?.GetComponent<UnitElementalFury>();
    UnitElementalFury Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitElementalFury>()??u.AddComponent<UnitElementalFury>();}return s;}
    List<UnitLegacy> Elements=>Ensure()?.Elements;
    UnitCapabilities _savedCapabilities;
    bool _savedUntargetable;
    bool _savedPathing;
    int _expireTick;
    bool _active;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public IReadOnlyList<string> ElementUnitRawcodes { get; private set; }=[];
    public float TransformationDuration { get; private set; }
    public string ElementBuffRawcode { get; private set; }="";
    public bool Active=>_active;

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

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        if(_active)FinishTransformation(HasSurvivor);
        if(!Owner.Alive||ElementUnitRawcodes.Count==0)return;
        Elements.Clear();
        _savedCapabilities=Owner.Capabilities;
        _savedUntargetable=Owner.Untargetable;
        _savedPathing=Owner.PathingEnabled;
        Owner.Capabilities&=~(UnitCapabilities.Movement|UnitCapabilities.Attack
            |UnitCapabilities.Orders|UnitCapabilities.Ai|UnitCapabilities.Pathing
            |UnitCapabilities.Selectable|UnitCapabilities.Renderable);
        Owner.Untargetable=true;
        Owner.World.SetUnitPathing(Owner,false);
        Owner.AddState(StateModType.Invulnerable);
        _expireTick=Owner.World.Tick+(int)MathF.Ceiling(TransformationDuration/World.TickSeconds);
        _active=true;

        for(int index=0;index<ElementUnitRawcodes.Count;index++)
        {
            float angle=Owner.Facing+MathF.PI*2*index/ElementUnitRawcodes.Count;
            Vec2 position=Owner.Pos+new Vec2(MathF.Cos(angle),MathF.Sin(angle))*64;
            UnitLegacy element=RuntimeAbilityFactory.SpawnSummoned(objects,Owner,
                ElementUnitRawcodes[index],position,TransformationDuration,
                ElementBuffRawcode);
            if(element!=null)Elements.Add(element);
        }
        // Native 5b9069 installs its active count only if creation succeeded.
        // Missing object data must not kill the original hero.
        if(Elements.Count==0)FinishTransformation(true);
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!_active)return;
        bool survivor=HasSurvivor;
        if(!survivor)FinishTransformation(false);
        else if(Owner.World.Tick>=_expireTick)FinishTransformation(true);
    }
    bool HasSurvivor=>Elements.Any(unit=>unit?.Alive==true&&!unit.Removed);

    public override void OnDeath()
    {
        if(_active)FinishTransformation(false,killOwner:false);
        base.OnDeath();
    }
    public override void OnRemove()
    {
        // CAbilityElementalFury +a4 (5a81a0) restores the source and retires
        // the outstanding missile; removal must not strand a hidden hero.
        if(_active)FinishTransformation(HasSurvivor);
        base.OnRemove();
    }

    void FinishTransformation(bool reviveOwner,bool killOwner=true)
    {
        if(!_active)return;
        _active=false;
        UnitLegacy survivor=Elements.FirstOrDefault(unit=>unit?.Alive==true&&!unit.Removed);
        if(survivor!=null)Owner.Pos=survivor.Pos;
        foreach(UnitLegacy element in Elements.Where(unit=>unit?.Alive==true).ToArray())
            element.Death.Die(Owner);
        Elements.Clear();
        Owner.Capabilities=_savedCapabilities;
        Owner.Untargetable=_savedUntargetable;
        Owner.World?.SetUnitPathing(Owner,_savedPathing);
        Owner.RemoveState(StateModType.Invulnerable);
        if(!reviveOwner&&killOwner&&Owner.Alive)Owner.Death.Die(null);
    }
}
