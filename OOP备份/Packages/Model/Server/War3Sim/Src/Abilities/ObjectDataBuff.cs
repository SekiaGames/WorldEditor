

namespace ET.OpenWC3;

[EnableClass]
public sealed class ObjectDataBuff : Ability, IMovementSpeedLimits
{
    AbilityUnattachedState _unattachedStorage = new();
    public ref AbilityUnattachedState _unattached => ref _unattachedStorage;
    public ObjectDataBuff() { this._intrinsicMorphPersistence = true; }

    internal ObjectDataBuff(bool positive, bool magic, bool timedLife, bool stealable)
    {
        this._intrinsicMorphPersistence = true;
        this._positive = positive;
        this._magic = magic;
        this.TimedLife = timedLife;
        this._spellStealable = stealable;
        this.BuffState.DisplayMarker = true;
    }

    public float MinimumMovementSpeed => this.BuffState.PolymorphMovementForm.GetFloat("minSpd", 0);
    public float MaximumMovementSpeed => this.BuffState.PolymorphMovementForm.GetFloat("maxSpd", 0);
}
