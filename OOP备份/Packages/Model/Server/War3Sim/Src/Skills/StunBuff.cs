namespace ET.OpenWC3;



public sealed class StunBuff : Buff
{
    // Default false also preserves cleanup of previously saved active buffs.
    bool ControlSuppressed
    {
        get => ET.OpenWC3.Game.StunControlStateSystem.Suppressed(this);
        set => ET.OpenWC3.Game.StunControlStateSystem.SetSuppressed(this, value);
    }
    // Native BPSE (CBuffPause) and BSTN (CBuffStun) are separate classes.
    // Custom BuffID metadata does not change the native class used for lookup.
    public string NativeClassId { get; init; }="BSTN";
    // CBuffPause +1D8=4BEC60 and CBuffStun +1D8=4BECE0 return 0;
    // priest Dispel's native filter requires this magic predicate.
    // +330=3DCD20 delegates to the same nonmagic predicate.
    public override bool AutoDispel => false;
    // Native CBuffStun +334=3DD150 rejects Spell Steal independently of dispel.
    public override string Name => "眩晕";
    public StunBuff(float duration) { _positive = false; _magic = false; _spellStealable = false; Duration = duration; }
    public void RefreshDuration(float duration)
    {
        // 514520/514770 -> 514320 only extends a running timer. Keeping its
        // absolute tick also avoids shortening it through float rounding.
        if(!Permanent&&duration>0&&duration<=RemainingSeconds)return;
        Permanent=duration<=0;
        Duration=Permanent?0:duration;
        RefreshExpiration();
    }
    protected override void OnBuffAdd()
    {
        // BSTN 512E10 and BPSE 512B00/513D50 initialize their object
        // without acquiring real control for an illusion source.
        ControlSuppressed=Caster?.IsIllusion==true;
        if(!ControlSuppressed)Owner.AddState(StateModType.Stun);
    }
    protected override void OnBuffRemove()
    {
        if(ControlSuppressed)return;
        Owner.RemoveState(StateModType.Stun);
        ControlSuppressed=true;
    }
}
