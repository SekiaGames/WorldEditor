namespace ET.OpenWC3;

public sealed class AbilityDisplayBuff : Buff
{
    public AbilityDisplayBuff(bool positive = true, bool magic = true, bool timedLife = false,
        bool stealable = false)
    {
        _positive = positive;
        _magic = magic;
        TimedLife = timedLife;
        _spellStealable = stealable;
    }

    public override string Name => ObjectData?.GetString("Bufftip",
        Rawcode.Length > 0 ? Rawcode : "Buff") ?? (Rawcode.Length > 0 ? Rawcode : "Buff");

    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
}
