﻿using System.Collections.Generic;
using ET.OpenWC3.Pathing;
namespace ET.OpenWC3;

public enum BuffAbilityFamily { Default }

[EnableClass]
public sealed class ObjectDataAbility : Ability, IMovementSpeedLimits
{
    public bool IsBuffKind;
    AbilityUnattachedState _unattachedStorage = new();
    public ref AbilityUnattachedState _unattached => ref _unattachedStorage;
    public ObjectDataAbility() { }
    public ObjectDataAbility(bool isBuffKind)
    {
        IsBuffKind = isBuffKind;
        if (isBuffKind) this._intrinsicMorphPersistence = true;
    }
    public ObjectDataAbility(ET.OpenWC3.Game.War3ObjectData objects) { _unattached.ObjectsSource = objects; }
    public ObjectDataAbility(int incomingDamagePriority) { this._incomingDamagePriority = incomingDamagePriority; }
    internal ObjectDataAbility(bool isBuffKind, bool positive, bool magic, bool timedLife, bool stealable)
    {
        IsBuffKind = isBuffKind;
        this._intrinsicMorphPersistence = true;
        this._positive = positive;
        this._magic = magic;
        this.TimedLife = timedLife;
        this._spellStealable = stealable;
        this.BuffState.DisplayMarker = true;
    }
    public ref HeroStat Str => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Str;
    public ref HeroStat Agi => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Agi;
    public ref HeroStat Int => ref ET.OpenWC3.Game.HeroAbilityStateSystem.Live(this).Int;
    public float MinimumMovementSpeed => this.BuffState.PolymorphMovementForm.GetFloat("minSpd", 0);
    public float MaximumMovementSpeed => this.BuffState.PolymorphMovementForm.GetFloat("maxSpd", 0);
}
