using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityGrabTree（Agra）：以可破坏物为目标，移除树木并挂载 Bgra 持树状态。
/// DataA/B 是施法前摇/恢复，DataC/D 是禁用/启用的零基武器索引，DataE 是攻击次数。
/// </summary>


public sealed class RuntimeGrabTreeAbility(War3ObjectData objects) : Ability
{
    internal void ApplyOnAdd()
    {
        OrderId="grabtree";
    }

    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Destructable;

    public float AttackSpeedBonus=>GetLevelFloat("DataA",0,0);
    public float DamageBonus=>GetLevelFloat("DataB",0,0);
    public float TreeDamageBonus=>GetLevelFloat("DataC",0,0);
    public int EnabledAttackIndex=>GetLevelInt("DataD",0,0);
    public int MaximumAttacks=>Math.Max(0,GetLevelInt("DataE",0,0));
    public string GrabTreeBuffRawcode { get {
        string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }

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
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Grab Tree")??"Grab Tree";
    public int MaximumAttacks=>maximumAttacks;
    public int EnabledAttackIndex=>enabledAttackIndex;
    public float AttackSpeedBonus=>attackSpeedBonus;
    public float DamageBonus=>damageBonus;
    public float TreeDamageBonus=>treeDamageBonus;

    protected override void OnBuffAdd()=>GrabTreeBuffSystem.OnBuffAdd(this);

    // Research recomputes weapon flags; reapply the still-active tree state.
    public void ReapplyAfterTechRefresh()=>GrabTreeBuffSystem.ReapplyAfterTechRefresh(this);

    protected override void OnBuffRemove()=>GrabTreeBuffSystem.OnBuffRemove(this);
}
