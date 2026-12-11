﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

// ANse (rsps): nearby friendly units each block their next hostile targeted spell.
// Unlike the ANss equipment ability, the rune grants a consumable buff, not a cooldown.


public sealed class RuntimeSpellShieldRuneAbility(War3ObjectData objects):Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        string id=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",Math.Max(1,Level));
        if(id.Length>4)id=id[..4];
        foreach(UnitLegacy recipient in RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,ConfiguredAreaOfEffect).Where(unit=>unit.Alive&&!unit.Removed
                    &&Owner.World.AreAllied(Owner,unit)
                    &&Vec2.Dist(Owner.Pos,unit.Pos)<=ConfiguredAreaOfEffect
                    &&(!HasConfiguredTargets||unit.CanBeTargetedBy(Owner,ConfiguredTargets,useHeroSpellRules:true))).ToArray())
        {
            foreach(var old in recipient.Abilities.OfType<RuntimeSpellShieldRuneBuff>().ToArray())
                recipient.RemoveAbility(old);
            var buff=new RuntimeSpellShieldRuneBuff{Owner=recipient};
            if(objects?.GetBuff(id) is {} data)buff.BindBuffObjectData(id,data,Math.Max(1,Level),Owner,this);
            buff.ApplyDuration(RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",Math.Max(1,Level),0),
                RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",Math.Max(1,Level),0));
            recipient.AddAbility(buff);
        }
    }
}



public sealed class RuntimeSpellShieldRuneBuff:Buff
{
    public RuntimeSpellShieldRuneBuff() { IncomingSpellBlockPriority = 0x2b; }

    public override string Name=>ObjectData?.GetString("Bufftip",Rawcode)??Rawcode;
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    public override bool TryBlockIncomingAbility(Ability ability)
    {
        if(Owner?.Alive!=true||Owner.IsIllusion||ability?.Owner is not {} caster
            ||!NativeSpellTargetRules.IsMagicalEffect(ability.ToSpellTargetSnapshot())||Owner.World.AreAllied(Owner,caster))return false;
        Owner.RemoveAbility(this);
        return true;
    }
}
