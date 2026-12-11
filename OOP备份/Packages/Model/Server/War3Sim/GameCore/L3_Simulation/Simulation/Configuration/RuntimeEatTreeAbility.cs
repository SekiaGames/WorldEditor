﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Aeat: eat a tree at DataA, recover for DataB, restore DataC over Dur.</summary>


public sealed class RuntimeEatTreeAbility : Ability

{
    readonly War3ObjectData _objects;
    public RuntimeEatTreeAbility(War3ObjectData objects) { _objects = objects; _isPassiveOverride = false; }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Destructable;
    public float TotalHealing=>Math.Max(0,GetLevelFloat("DataC"));
    public float HealingDuration=>Math.Max(0,GetLevelFloat(Owner?.IsHero==true?"HeroDur":"Dur"));
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override bool CheckCanTargetDestructable(object target,Vec2 point)
    {
        if(target is not JassGameNatives.DestructableRef { Removed:false,Invulnerable:false,Life:>0,DeathProcessed:false } tree)
            return false;
        int type=tree.TypeId;
        string id=new(new[]{(char)(type>>24&255),(char)(type>>16&255),(char)(type>>8&255),(char)(type&255)});
        DestructableTypeData data=_objects?.GetDestructable(id);
        return tree.TargType.Contains("tree",StringComparison.OrdinalIgnoreCase)
            ||data?.GetString("targType","").Contains("tree",StringComparison.OrdinalIgnoreCase)==true
            ||data?.GetString("category","").Equals("T",StringComparison.OrdinalIgnoreCase)==true;
    }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>Owner?.Alive==true&&!Owner.Removed
        &&TotalHealing>0&&HealingDuration>0
        &&base.CheckCanUse(target,point)
        &&(!IsCasting||CheckCanTargetDestructable(CastTargetDestructable,point));
    public override void OnEffectDestructable(object target,Vec2 point)
    {
        if(Owner?.Alive!=true||Owner.Removed||!CheckCanTargetDestructable(target,point))return;
        Owner.World.SceneJass?.ConsumeTree(target,()=>
        {
            var old=Owner.Abilities.OfType<RuntimeEatTreeBuff>().FirstOrDefault();
            if(old!=null){old.Refresh(TotalHealing,HealingDuration);return;}
            var buff=new RuntimeEatTreeBuff();
            string id=BuffRawcodes.FirstOrDefault()??"Beat";
            var data=_objects?.GetBuff(id);
            if(data!=null)buff.BindBuffObjectData(id,data,Math.Max(1,Level),Owner,this);
            else buff.BindObjectData(id,ObjectData,Math.Max(1,Level));
            buff.Refresh(TotalHealing,HealingDuration);
            Owner.AddAbility(buff);
        });
    }
}



public sealed class RuntimeEatTreeBuff : Buff
{
    float _remaining,_perSecond;
    public void Refresh(float amount,float duration)
    {
        Duration=_remaining=Math.Max(World.TickSeconds,duration);
        _perSecond=Math.Max(0,amount)/Duration;
        Permanent=false;
        RefreshExpiration();
    }
    protected override void OnBuffAdd(){}
    protected override void OnBuffRemove(){}
    public override void OnTick(float dt)
    {
        float elapsed=Math.Min(_remaining,Math.Max(0,dt));
        if(Owner.Alive)Owner.Heal(_perSecond*elapsed);
        _remaining-=elapsed;
        if(_remaining<=.00001f)Owner.RemoveAbility(this);
    }
}
