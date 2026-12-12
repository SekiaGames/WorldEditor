namespace ET.OpenWC3;



public sealed class SilenceBuff : Buff
{
        public override string Name => "沉默";
    public SilenceBuff(float duration) { _positive = false; Duration = duration; }
    protected override void OnBuffAdd() => Owner.AddState(StateModType.Silence);
    protected override void OnBuffRemove() => Owner.RemoveState(StateModType.Silence);
}
