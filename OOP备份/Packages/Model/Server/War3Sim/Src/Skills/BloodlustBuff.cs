namespace ET.OpenWC3;

// 增量 apply/undo (对标 CBuffSlow): OnBuffAdd 改累加字段, OnBuffRemove 精确反向; 数值按施放等级


public sealed class BloodlustBuff : Buff
{
    public override string Name => "嗜血";
    public float AtkSpd = 0.4f, MoveSpd = 75f;
    protected override void OnBuffAdd() { Owner.AttackSpeedBonusPct += AtkSpd; Owner.SpeedBonus += MoveSpd; }
    protected override void OnBuffRemove() { Owner.AttackSpeedBonusPct -= AtkSpd; Owner.SpeedBonus -= MoveSpd; }
}
