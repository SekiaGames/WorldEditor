using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Achd: 57dac0 calls +42c/524220 on survivors of a flying carrier.</summary>


public sealed class RuntimeCargoHoldDeathAbility : Ability
{
    readonly War3ObjectData _objects;
    public RuntimeCargoHoldDeathAbility(War3ObjectData objects) { _objects = objects; _isPassiveOverride = true; }
    public void OnPassengerReleased(UnitLegacy passenger)
    {
        if(passenger?.Alive!=true||passenger.Removed)return;
        int level=Math.Max(1,Level);
        float duration=RuntimeAbilityNumbers.ReadFloat(ObjectData,passenger.UsesHeroSpellRules?"HeroDur":"Dur",level,0);
        if(duration<=0)return;
        var buff=new RuntimePurgeBuff(
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0),
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0),duration,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0),spellStealable:false);
        string id="Bchd";var data=_objects?.GetBuff(id);
        if(data!=null)buff.BindBuffObjectData(id,data,level,Owner,this);
        else buff.BindObjectData(id,ObjectData,level);
        buff.Caster=Owner;buff.SourceAbility=this;buff.Duration=duration;
        passenger.AddAbility(buff);
    }
}


public sealed class RuntimeCargoCrashBuff : RuntimePurgeBuff
{
    readonly float _movementStages;
    readonly float _attackStages;
    readonly float _duration;
    readonly float _pause;
    public RuntimeCargoCrashBuff(float movementStages,float attackStages,float duration,float pause) : base(movementStages,attackStages,duration,pause) { _movementStages=movementStages; _attackStages=attackStages; _duration=duration; _pause=pause; _spellStealable=false; }

}
