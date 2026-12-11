using System;
namespace ET.OpenWC3;

// 剑刃风暴施法者 Buff (对标 CBuffWhirlWindCaster): onTick 周期 AoE + 魔免 + 缴械


public sealed class WhirlWindCasterBuff : Buff
{
    public override string Name => "剑刃风暴";
    readonly WhirlWind _ability;
    readonly float _pulseDamage;
    int _pulsesRemaining;
    float _tickAcc;
    bool _cleanupDone;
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
        Owner.AddState(StateModType.MagicImmune);      // 对标 addUnitType MAGIC_IMMUNE
        Owner.AddState(StateModType.Disarm);           // 对标 DISABLE_ATTACK (旋转中不能普攻)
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
    void RunCleanup()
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
    // 对标 onTick: 每 DamageInterval 对范围内敌人造成 DPS 伤害
    public override void OnTick(float dt)
    {
        if (!Owner.Alive) return;
        _tickAcc += dt;
        while (_pulsesRemaining>0&&_tickAcc >= WhirlWind.DamageInterval)
        {
            _tickAcc -= WhirlWind.DamageInterval;
            _pulsesRemaining--;
            if(_pulsesRemaining==0)RunCleanup();   // 原版最后一次脉冲先清理后分发
            var w = Owner.World;
            // 池化版(报告 B11): 立即遍历完即归还。
            var targets = w.RentSpellTargetsInRange(Owner, Owner.Pos, _ability.AreaOfEffect,
                _ability.ConfiguredTargets, useHeroSpellRules:true);
            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    targets[i].TakeDamage(new DamageData { Source = Owner,
                        Amount = _pulseDamage,
                        AttackType = AttackType.Spells, DamageType = DamageType.Enhanced,
                        WeaponSound = WeaponSound.Whoknows });
                }
            }
            finally { w.ReturnUnitList(targets); }
        }
        // Native 5891a0 dispatches the last pulse even after its cleanup call.
        // Remove only after dispatch here so expiry cannot lose that pulse;
        // RunCleanup is a no-op now, the states were already reverted above.
        if(_pulsesRemaining==0)Owner.RemoveAbility(this);
    }
}
