namespace ET.OpenWC3;

// 沉默 Buff: 时限 + 沉默状态(计数式, 对标 StateModBuff DISABLE_SPELLS)


public sealed class SilenceBuff : Buff
{
        public override string Name => "沉默";
    public SilenceBuff(float duration) { _positive = false; Duration = duration; }
    protected override void OnBuffAdd() => Owner.AddState(StateModType.Silence);
    protected override void OnBuffRemove() => Owner.RemoveState(StateModType.Silence);
}
