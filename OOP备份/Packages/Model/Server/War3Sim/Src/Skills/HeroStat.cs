namespace ET.OpenWC3;

// 英雄单属性 (对标 HeroStatValue): 基础 + 每级成长 + 加成

public sealed record HeroStat
{
    public int Base;
    public float PerLevel;
    public int Bonus;
    public int CurrentBase { get; private set; }
    public int Current { get; private set; }
    public HeroStat(int baseVal, float perLevel) { Base = baseVal; PerLevel = perLevel; }
    public void Calculate(int level)
    {
        CurrentBase = Base + (int)((level - 1) * PerLevel);
        Current = CurrentBase + Bonus;
    }
}
