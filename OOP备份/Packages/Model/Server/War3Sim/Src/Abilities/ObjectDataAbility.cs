using System.Collections.Generic;
using ET.OpenWC3.Pathing;
namespace ET.OpenWC3;

[EnableClass]
public sealed class ObjectDataAbility : Ability
{
    AbilityUnattachedState _unattachedStorage = new();
    public ref AbilityUnattachedState _unattached => ref _unattachedStorage;
    public ObjectDataAbility() { }
    public ObjectDataAbility(ET.OpenWC3.Game.War3ObjectData objects) { _unattached.ObjectsSource = objects; }
    public ObjectDataAbility(int incomingDamagePriority) { this._incomingDamagePriority = incomingDamagePriority; }
    public ref HeroStat Str => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Str;
    public ref HeroStat Agi => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Agi;
    public ref HeroStat Int => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Int;
}
