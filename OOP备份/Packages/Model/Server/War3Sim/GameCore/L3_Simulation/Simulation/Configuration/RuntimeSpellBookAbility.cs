using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Spell Book（Aspb）运行时容器。按当前等级创建 DataA 中的内部能力；
/// DataB 控制共享冷却，DataC/DataD 是最小/最大技能数，DataE 是基础命令。
/// </summary>


public sealed class RuntimeSpellBookAbility : Ability
{
    public RuntimeSpellBookAbility() { _isPassiveOverride = false; }
    readonly War3ObjectData _objects;
    readonly List<Ability> _createdChildren=new();

    public RuntimeSpellBookAbility(War3ObjectData objects)=>_objects=objects;

    public IReadOnlyList<Ability> Children => _createdChildren;
    public IReadOnlyList<string> SpellRawcodes { get; private set; }
        =Array.Empty<string>();
    public bool SharedCooldown { get; private set; }
    public int MinimumSpells { get; private set; }
    public int MaximumSpells { get; private set; }
    public string BaseOrderId { get; private set; }="";
    public int MenuOrderId { get; private set; }=0xd0280;

    public void RefreshSpellBookData()
    {
        int level=Math.Max(1,Level);
        SpellRawcodes=ParseRawcodes(RuntimeAbilityNumbers.ReadString(
            ObjectData,"DataA",level));
        SharedCooldown=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataB",level,0)!=0;
        MinimumSpells=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataC",level,SpellRawcodes.Count));
        MaximumSpells=Math.Clamp(RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataD",level,SpellRawcodes.Count),0,11);
        BaseOrderId=RuntimeAbilityNumbers.ReadString(
            ObjectData,"DataE",1,"spellbook");
        if(string.IsNullOrWhiteSpace(BaseOrderId))BaseOrderId="spellbook";
        MenuOrderId=OrderIdTable.ByName.TryGetValue(BaseOrderId.Trim().ToLowerInvariant(),out int order)
            ?order:0xd0280;
        OrderId=BaseOrderId;
    }

    public override void OnAdd()
    {
        RefreshSpellBookData();
        SynchronizeChildren();
    }

    public override void OnLevelUp()
    {
        RefreshSpellBookData();
        SynchronizeChildren();
    }

    public override void OnLevelDown()
    {
        RefreshSpellBookData();
        SynchronizeChildren();
    }

    public override void OnSpawn()
    {
        if(SpellBookSystem.Pending(this))SynchronizeChildren();
    }

    public override void OnRemove()
    {
        SpellBookSystem.Clear(this);
        RemoveCreatedChildren();
    }

    // Normal books share a menu by base order. Item books keep their own item context.
    public bool SharesMenuWith(RuntimeSpellBookAbility other)=>other!=null
        &&ReferenceEquals(Owner,other.Owner)
        &&ReferenceEquals(SourceItem,other.SourceItem)
        &&MenuOrderId==other.MenuOrderId;

    // Game.dll 6f4e3ce8 / 6f4e3d80: dice count then swap-with-tail draws.
    public static int[] SelectSpellIndices(int minimum,int maximum,int candidates,Func<uint> next)
    {
        int max=Math.Clamp(maximum,0,Math.Min(11,Math.Max(0,candidates)));
        int min=Math.Clamp(minimum,0,max);
        if(min==max)return Enumerable.Range(0,max).ToArray();
        int count=min+1+(int)(((ulong)next()*(uint)(max-min))>>32);
        int[] pool=Enumerable.Range(0,Math.Min(11,candidates)).ToArray();
        var result=new int[count];
        int remaining=pool.Length;
        for(int i=0;i<count;i++)
        {
            int index=(int)(((ulong)next()*(uint)remaining)>>32);
            result[i]=pool[index];
            pool[index]=pool[--remaining];
        }
        return result;
    }

    public override void OnOwnerAbilityCast(Ability ability)
    {
        if(!SharedCooldown||ability==null
            ||!ReferenceEquals(ability.ContainerAbility,this))return;
        foreach(Ability child in _createdChildren)
            if(!ReferenceEquals(child,ability))
                child.CdRemaining=Math.Max(child.CdRemaining,ability.CdRemaining);
    }

    void SynchronizeChildren()
    {
        if(Owner==null||_objects==null)return;
        RemoveCreatedChildren();
        string[] candidates=SpellRawcodes.Where(id=>_objects.GetAbility(id)!=null).Take(11).ToArray();
        int max=Math.Min(MaximumSpells,candidates.Length);
        SpellBookSystem.SetPending(this,Owner.World==null&&Math.Min(MinimumSpells,max)!=max);
        if(SpellBookSystem.Pending(this))return;
        foreach(int index in SelectSpellIndices(MinimumSpells,MaximumSpells,candidates.Length,
            ()=>Owner.World.SpellBookRng.NextUInt()))
        {
            string rawcode=candidates[index];
            if(IsAncestor(rawcode))continue;
            Ability created=SkillRegistry.CreateAll(rawcode,
                    id=>_objects.GetAbility(id))
                .FirstOrDefault();
            if(created==null)continue;
            created=RuntimeAbilityFactory.Specialize(created,
                _objects.GetAbility(rawcode),_objects,learnable:false);
            created.ContainerRawcode=Rawcode;
            created.ContainerAbility=this;
            created.SourceItem=SourceItem;
            _createdChildren.Add(created);
            if(!Owner.AddAbilityAndInitialize(created))_createdChildren.Remove(created);
        }
    }

    bool IsAncestor(string rawcode)
    {
        for(Ability parent=this;parent!=null;parent=parent.ContainerAbility)
            if(string.Equals(parent.Rawcode,rawcode,StringComparison.Ordinal))return true;
        return false;
    }

    void RemoveCreatedChildren()
    {
        if(Owner==null)
        {
            _createdChildren.Clear();
            return;
        }
        foreach(Ability child in _createdChildren.ToArray())
            if(Owner.Abilities.Items.Contains(child))
                Owner.Abilities.Remove(child);
        _createdChildren.Clear();
    }

    static IReadOnlyList<string> ParseRawcodes(string value)=>
        (value??"").SplitConfig(',', ';',
                StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Where(item=>item.Length>=4&&item!="----")
            .Select(item=>item[..4])
            .ToArray();
}
