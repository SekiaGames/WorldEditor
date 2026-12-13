using System;
using ET.OpenWC3.Game;
namespace ET.OpenWC3;



public sealed class EnduranceAuraBuff : AuraBuff
{
    public float MoveSpeedPct;      // 移动速度加成(比例, 0.1 = +10%)
    public float AttackSpeedPct;    // 攻击速度加成(比例, 0.05 = +5%)
    float AppliedSpeed
    {
        get => LegacyAuraBuffSystem.EnduranceAppliedSpeed(this);
        set => LegacyAuraBuffSystem.SetEnduranceAppliedSpeed(this, value);
    }
    float AppliedAttack
    {
        get => LegacyAuraBuffSystem.EnduranceAppliedAttack(this);
        set => LegacyAuraBuffSystem.SetEnduranceAppliedAttack(this, value);
    }
    internal double Remaining
    {
        get => LegacyAuraBuffSystem.EnduranceRemaining(this);
        set => LegacyAuraBuffSystem.SetEnduranceRemaining(this, value);
    }

    public override string Name => "耐久";

    protected override void OnBuffAdd()
    {
        RefreshModifiers();
    }

    internal void RefreshModifiers()
    {
        float speed=Owner.Stats.MoveSpeedBase*MoveSpeedPct;
        Owner.Stats.SpeedBonus+=speed-AppliedSpeed;
        Owner.Stats.AttackSpeedBonusPct+=AttackSpeedPct-AppliedAttack;
        AppliedSpeed=speed;AppliedAttack=AttackSpeedPct;
    }

    public bool RefreshFrom(EnduranceAura aura,int level,float move,float attack)
    {
        const float epsilon=.001f;
        // Original 4c9890 rejects only if both incoming components are weaker.
        if(move<MoveSpeedPct&&MathF.Abs(move-MoveSpeedPct)>=epsilon
            &&attack<AttackSpeedPct&&MathF.Abs(attack-AttackSpeedPct)>=epsilon)return false;
        Remaining=4f;Source=aura.Owner;SourceAura=aura;AuraLevel=level;
        if(move>MoveSpeedPct&&MathF.Abs(move-MoveSpeedPct)>=epsilon)MoveSpeedPct=move;
        if(attack>AttackSpeedPct&&MathF.Abs(attack-AttackSpeedPct)>=epsilon)AttackSpeedPct=attack;
        RefreshModifiers();return true;
    }


    protected override void OnBuffRemove()
    {
        Owner.Stats.SpeedBonus -= AppliedSpeed;
        Owner.Stats.AttackSpeedBonusPct -= AppliedAttack;
        AppliedSpeed = AppliedAttack = 0f;
    }
}
