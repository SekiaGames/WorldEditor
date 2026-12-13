using System;
using System.Linq;
namespace ET.OpenWC3.Game;

// ANse (rsps): nearby friendly units each block their next hostile targeted spell.
// Unlike the ANss equipment ability, the rune grants a consumable buff, not a cooldown.


public sealed class RuntimeSpellShieldRuneAbility(War3ObjectData objects):Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>SpellShieldRuneAbilitySystem.OnEffect(this,target,point);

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
