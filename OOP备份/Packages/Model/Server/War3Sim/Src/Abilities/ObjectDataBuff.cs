

namespace ET.OpenWC3;

public sealed class ObjectDataBuff : Ability, IMovementSpeedLimits
{
    public ObjectDataBuff() { this._intrinsicMorphPersistence = true; }

    internal ObjectDataBuff(bool positive, bool magic, bool timedLife, bool stealable)
    {
        this._intrinsicMorphPersistence = true;
        this._positive = positive;
        this._magic = magic;
        this.TimedLife = timedLife;
        this._spellStealable = stealable;
        BuffState.DisplayMarker = true;
    }

    public float MinimumMovementSpeed => BuffState.PolymorphMovementForm.GetFloat("minSpd", 0);
    public float MaximumMovementSpeed => BuffState.PolymorphMovementForm.GetFloat("maxSpd", 0);
}
