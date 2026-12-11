using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityGrabTree（Agra）：以可破坏物为目标，移除树木并挂载 Bgra 持树状态。
/// DataA/B 是施法前摇/恢复，DataC/D 是禁用/启用的零基武器索引，DataE 是攻击次数。
/// </summary>


public sealed class RuntimeGrabTreeAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Destructable;
    public float AttackSpeedBonus { get; private set; }
    public float DamageBonus { get; private set; }
    public float TreeDamageBonus { get; private set; }
    public int EnabledAttackIndex { get; private set; }
    public int MaximumAttacks { get; private set; }
    public string GrabTreeBuffRawcode { get; private set; }="";

    public void RefreshGrabTreeData()
    {
        int level=Math.Max(1,Level);
        AttackSpeedBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        DamageBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        TreeDamageBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        EnabledAttackIndex=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataD",level,0);
        MaximumAttacks=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataE",level,0));
        OrderId="grabtree";
        GrabTreeBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(GrabTreeBuffRawcode.Length>4)
            GrabTreeBuffRawcode=GrabTreeBuffRawcode[..4];
    }

    public override void OnLevelUp()=>RefreshGrabTreeData();
    public override void OnLevelDown()=>RefreshGrabTreeData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>Owner?.Alive==true&&!Owner.Removed
        &&base.CheckCanUse(target,point)
        &&(!IsCasting||CheckCanTargetDestructable(CastTargetDestructable,point));

    public override bool CheckCanTargetDestructable(object target,Vec2 point)
    {
        if(target is not JassGameNatives.DestructableRef {Removed:false,Invulnerable:false,Life:>0,DeathProcessed:false} tree)return false;
        string id=War3DestructableTypeNames.Name(
            Owner?.World?.SceneRef.Entity,tree.TypeId);
        var data=objects.GetDestructable(id);
        return tree.TargType.Contains("tree",StringComparison.OrdinalIgnoreCase)
            ||data?.GetString("targType").Contains("tree",StringComparison.OrdinalIgnoreCase)==true
            ||data?.GetString("category").Equals("T",StringComparison.OrdinalIgnoreCase)==true;
    }

    public override void OnEffectDestructable(object target,Vec2 point)
    {
        if(Owner?.Alive!=true||Owner.Removed||IsDisabled||!CheckCanTargetDestructable(target,point))return;
        Owner.World.SceneJass?.ConsumeTree(target,()=>GrantTree());
    }
    void GrantTree()
    {
        foreach(RuntimeGrabTreeBuff old in Owner.Abilities
                    .OfType<RuntimeGrabTreeBuff>().ToArray())
            Owner.RemoveAbility(old);
        var buff=new RuntimeGrabTreeBuff(MaximumAttacks,
            EnabledAttackIndex,AttackSpeedBonus,DamageBonus,TreeDamageBonus);
        BuffTypeData data=objects?.GetBuff(GrabTreeBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(
            GrabTreeBuffRawcode,data,Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(
            GrabTreeBuffRawcode,ObjectData,Math.Max(1,Level));
        Owner.AddAbility(buff);
    }
}


public sealed class RuntimeGrabTreeBuff(int maximumAttacks,int enabledAttackIndex,
    float attackSpeedBonus,float damageBonus,float treeDamageBonus) : Buff
{
    bool _addedUpgradeAnimation;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Grab Tree")??"Grab Tree";
    UnitGrabTree State()=>Owner.EcsUnit?.GetComponent<UnitGrabTree>();
    public int AttacksRemaining
    {
        get{var s=State();return s==null||s.AttacksRemaining<0?maximumAttacks:s.AttacksRemaining;}
        private set{var s=State();if(s!=null&&s.AttacksRemaining>=0)s.AttacksRemaining=value;}
    }
    public int MaximumAttacks=>maximumAttacks;
    public int EnabledAttackIndex=>enabledAttackIndex;
    public float AttackSpeedBonus=>attackSpeedBonus;
    public float DamageBonus=>damageBonus;
    public float TreeDamageBonus=>treeDamageBonus;

    protected override void OnBuffAdd()
    {
        ApplyWeaponOverride();
        // The stock MountainGiant MDX uses Stand/Walk/Attack Upgrade for
        // its held tree. Weapon flags alone leave the model fighting bare-handed.
        _addedUpgradeAnimation=Owner.AnimationProperties.Add("upgrade");
    }

    // Research recomputes weapon flags; reapply the still-active tree state.
    public void ReapplyAfterTechRefresh()=>ApplyWeaponOverride();

    void ApplyWeaponOverride()
    {
        // Original 5cae30 sets DataD, then clears DataC. When both identify
        // the same weapon, the clear takes precedence. DataC=-1 skips it.
        SetWeaponEnabled(enabledAttackIndex,true);
        if((int)treeDamageBonus!=-1)SetWeaponEnabled((int)treeDamageBonus,false);
    }
    protected override void OnBuffRemove()
    {
        if(_addedUpgradeAnimation)Owner.AnimationProperties.Remove("upgrade");
        // Original 5bbde0 performs the inverse operations, rather than
        // restoring a snapshot of the flags from before the buff was added.
        if((int)treeDamageBonus!=-1)SetWeaponEnabled((int)treeDamageBonus,true);
        SetWeaponEnabled(enabledAttackIndex,false);
    }
    void SetWeaponEnabled(int index,bool enabled)
    {
        for(int weaponIndex=0;weaponIndex<Owner.WeaponList.Count;weaponIndex++)
        {
            ref Weapon weapon=ref Owner.WeaponAt(weaponIndex);
            if(weapon.Slot==index+1)weapon.Enabled=enabled;
        }
    }
    public override void OnTick(float dt) { }

}
