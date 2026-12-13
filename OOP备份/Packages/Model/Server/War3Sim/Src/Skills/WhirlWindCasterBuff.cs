using System;
namespace ET.OpenWC3;



public sealed class WhirlWindCasterBuff : Buff
{
    protected override void OnBuffAdd()=>WhirlWindCasterBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>WhirlWindCasterBuffSystem.OnBuffRemove(this);
    public override string Name => "剑刃风暴";
    internal readonly WhirlWind _ability;
    internal readonly float _pulseDamage;
    internal int _pulsesRemaining;
    internal float _tickAcc;
    internal bool _cleanupDone;
    public WhirlWindCasterBuff(WhirlWind ability, float duration)
    {
        _ability=ability;
        // 592960 truncates Dur*5, clamps to one and divides total damage by
        // that count. Short/zero custom durations still have one pulse.
        _pulsesRemaining=Math.Max(1,(int)(duration*5));
        _pulseDamage=ability.DamagePerSecond*duration/_pulsesRemaining;
        Duration=_pulsesRemaining*WhirlWind.DamageInterval;
    }

    internal void RunCleanup()
    {
        if(_cleanupDone)return;
        _cleanupDone=true;
        Owner.RemoveState(StateModType.MagicImmune);
        Owner.RemoveState(StateModType.Disarm);
        Owner.RemoveState(StateModType.Silence);
        if(Owner.AnimationProperties.Contains("spin"))
            Owner.AnimationProperties.Remove("spin");
        Owner.AnimationRequestVersion++;
    }
}
