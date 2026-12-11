namespace ET.OpenWC3;

public sealed class AbilityDisplayBuff : Buff
{
    readonly bool _positive;
    readonly bool _magic;
    readonly bool _timedLife;
    readonly bool _stealable;

    public AbilityDisplayBuff(bool positive = true, bool magic = true, bool timedLife = false,
        bool stealable = false)
    {
        _positive = positive;
        _magic = magic;
        _timedLife = timedLife;
        TimedLife = timedLife;
        _stealable = stealable;
    }

    public override string Name => ObjectData?.GetString("Bufftip",
        Rawcode.Length > 0 ? Rawcode : "Buff") ?? (Rawcode.Length > 0 ? Rawcode : "Buff");

    public override bool Positive => _positive;

    public override bool Magic => _magic;

    public override bool SpellStealable => _stealable;

    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
}
