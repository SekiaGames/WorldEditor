using ET.OpenWC3.Game;
namespace ET.OpenWC3;

// ========== 狂战士(被动): 需先学 [致命一击] 至 2 级; 残血时攻速大幅提升 (前置依赖演示) ==========


public sealed class Berserk : Ability
{
    internal void ApplyOnRemove()
    {
        Active = false;
    }

    internal void ApplyOnAdd()
    {
        if (Level > 0) Activate();
    }

    public override string Name => "狂战士";
    public Berserk() { OrderId = "berserk"; Learnable = true; MaxLevel = 2; Level = 0; Prereq = typeof(CriticalStrike); PrereqLevel = 2; }


    void Activate() { Active = true; }
    internal bool Active { get => BerserkSystem.Active(this); set => BerserkSystem.SetActive(this, value); }
    internal float BonusValue() => Bonus();
    float Bonus() => 0.5f * Level;   // L1+50% L2+100% 攻速
}
