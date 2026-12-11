namespace ET.OpenWC3;

// ========== 狂战士(被动): 需先学 [致命一击] 至 2 级; 残血时攻速大幅提升 (前置依赖演示) ==========


public sealed class Berserk : Ability
{
    public override string Name => "狂战士";
    public Berserk() { OrderId = "berserk"; Learnable = true; MaxLevel = 2; Level = 0; Prereq = typeof(CriticalStrike); PrereqLevel = 2; }
    public override void OnAdd() { if (Level > 0) Activate(); }
    public override void OnRemove() { if (_active) { _active = false; Owner.AttackSpeedBonusPct -= Bonus(); } }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if (Level < 1) return;
        bool want = Owner.Life / Owner.MaxLife < 0.5f;   // 残血触发
        if (want && !_active) { _active = true; Owner.AttackSpeedBonusPct += Bonus(); {} }
        else if (!want && _active) { _active = false; Owner.AttackSpeedBonusPct -= Bonus(); }
    }
    void Activate() { _active = true; Owner.AttackSpeedBonusPct += Bonus(); }
    bool _active;
    float Bonus() => 0.5f * Level;   // L1+50% L2+100% 攻速
}
