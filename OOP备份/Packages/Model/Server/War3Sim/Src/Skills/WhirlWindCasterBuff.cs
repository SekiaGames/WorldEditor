using System;
namespace ET.OpenWC3;



public sealed class WhirlWindCasterBuff : Buff
{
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

    protected override void OnBuffAdd()
    {
        Owner.AddState(StateModType.MagicImmune);
        Owner.AddState(StateModType.Disarm);
        // 56f570 -> 46e150(1) adds the casting-disable counters; 570f20
        // -> 471600(1) removes only this source's contribution.
        Owner.AddState(StateModType.Silence);
        // 剑刃风暴旋转动画: 注入 spin 标签, 让渲染层切到旋转动作。
        if(!Owner.AnimationProperties.Contains("spin"))
            Owner.AnimationProperties.Add("spin");
        Owner.AnimationRequestVersion++;
    }
    protected override void OnBuffRemove() => RunCleanup();
    // Native 5891a0 runs 570f20 cleanup before the final 6b19e0 dispatch.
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
