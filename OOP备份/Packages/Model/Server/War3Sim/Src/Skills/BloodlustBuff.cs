namespace ET.OpenWC3;



public sealed class BloodlustBuff : Buff
{
    public override string Name => "嗜血";
    public float AtkSpd = 0.4f, MoveSpd = 75f;
    protected override void OnBuffAdd() { Owner.AttackSpeedBonusPct += AtkSpd; Owner.SpeedBonus += MoveSpd; }
    protected override void OnBuffRemove() { Owner.AttackSpeedBonusPct -= AtkSpd; Owner.SpeedBonus -= MoveSpd; }
}
