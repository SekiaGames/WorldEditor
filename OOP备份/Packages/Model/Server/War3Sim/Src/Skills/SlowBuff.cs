namespace ET.OpenWC3;



public sealed class SlowBuff : Buff
{
    public override string Name => "减速";
    public float AttackSpeedReduction, MoveSpeedReduction;   // 百分比(0.3=减30%)
    float _appliedAtkSpd, _appliedMove;
    public SlowBuff(float duration, float atkSpdReduce, float moveReduce)
    { Duration = duration; AttackSpeedReduction = atkSpdReduce; MoveSpeedReduction = moveReduce; _positive=false; }
    protected override void OnBuffAdd()
    {
        _appliedAtkSpd = AttackSpeedReduction; _appliedMove = Owner.MoveSpeedBase * MoveSpeedReduction;
        Owner.AttackSpeedBonusPct -= _appliedAtkSpd; Owner.SpeedBonus -= _appliedMove;
    }
    protected override void OnBuffRemove()
    { Owner.AttackSpeedBonusPct += _appliedAtkSpd; Owner.SpeedBonus += _appliedMove; }
}
