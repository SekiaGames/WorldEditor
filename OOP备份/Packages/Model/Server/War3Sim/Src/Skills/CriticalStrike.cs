using System;
using System.Linq;
namespace ET.OpenWC3;

// ========== E 致命一击: 被动, 普攻时概率暴击 (对标 §7.1 攻击伤害钩子 +0xf8/+0xfc) ==========


public sealed class CriticalStrike : Ability
{
    public int AttackEffectPriority=>0xb;
    public bool StopsAttackEffectSelection=>false; // 4c54e0 always returns zero.
    public override bool IsPassive=>true;
    // 5e3210's rounded five-percent buckets, shared by the native critical
    // and pulverize threshold functions. 4c50b0 resets attempts to one on proc.
    [StaticField]
    static readonly float[] ProcCoefficients=new uint[]
    {
        0x00000000u,0x3b79096cu,0x3c70d845u,0x3d03126fu,0x3d600d1cu,0x3da7bb30u,0x3de69ad4u,
        0x3e159b3du,0x3e39db23u,0x3e5fa440u,0x3e832ca5u,0x3e973190u,0x3eaaa64cu,0x3ec19653u,
        0x3ed73190u,0x3eebe0dfu,0x3f000000u,0x3f147454u,0x3f2aa64cu,0x3f45460bu,0x3f800000u,
    }.Select(BitConverter.UInt32BitsToSingle).ToArray();
    public static float NativeProcThreshold(float percent,int attempts)
        =>ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(
            ProcCoefficients[Math.Clamp((int)(percent*.2f+.5f),0,20)],attempts);
    UnitCriticalStrike State()=>Owner.EcsUnit?.GetComponent<UnitCriticalStrike>();
    UnitCriticalStrike EnsureState(){var s=State();if(s==null){var u=Owner.EcsUnit;if(u!=null)s=u.GetComponent<UnitCriticalStrike>()??u.AddComponent<UnitCriticalStrike>();}return s;}
    public override string Name => "致命一击";
    public CriticalStrike() { OrderId = "criticalstrike"; Learnable = true; MaxLevel = 3; Level = 0; }
    public void ApplyOutgoing(ref DamageData d,UnitLegacy target)
    {
        if(!d.IsAttack)return;
        if(!TryRoll(d.IsRanged))return;
        ApplyCrit(ref d);
        if(target!=null&&!Owner.IsIllusion&&GetLevelFloat("Data",3,0f)!=0&&target.Alive)
            ForcePunch(target,GetLevelFloat("Data",3,0f));
    }
    public void PrepareAttack(UnitLegacy target)=>PrepareAttack(target,Owner.Weapons.SelectWeapon(target));
    public void PrepareAttack(UnitLegacy target,Weapon weapon)
    {
        if(target?.Alive!=true)return;
        bool ranged=weapon.Present&&weapon.WeaponType==WeaponType.Missile
            ||weapon.Present&&Owner.TryGetAttackMissile(weapon,target,out _);
        if(!TryRoll(ranged))return;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.CritProc=true;
        execution.CritMultiplier=Math.Max(1f,GetLevelFloat("Data",2,0f));
        execution.CritBonus=GetLevelFloat("Data",3,0f);
        execution.CritRanged=ranged;
        execution.CritIllusion=Owner.IsIllusion;
        execution.CritCannotMiss=GetLevelFloat("Data",5,0f)!=0;
        return;
    }
    void ApplyCrit(ref DamageData damage)
    {
        damage.Amount=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(damage.Amount,Math.Max(1f,GetLevelFloat("Data",2,0f)));
        damage.Crit=true;
        damage.CannotMiss|=GetLevelFloat("Data",5,0f)!=0;
        damage.CriticalStrikeDisplayAmount=damage.Amount*damage.DamageMultiplier;
        if(damage.IsRanged&&!Owner.IsIllusion)damage.BonusAmount+=GetLevelFloat("Data",3,0f);
    }
    void ForcePunch(UnitLegacy target,float bonus)
        =>target.TakeDamage(new DamageData{Source=Owner,Amount=bonus,
            AttackType=AttackType.Spells,DamageType=DamageType.Force});
    bool TryRoll(bool ranged)
    {
        if (Level < 1 || IsDisabled || IsRuntimeLocked || Owner?.World==null) return false;
        // 原版 AOcr(AbilityData.slk): DataA=触发几率(15, 三等级恒定), DataB=倍率(2/3/4)。
        // 旧实现按等级线性推 chance/mult, 与原版完全不符, 改为优先读物编。
        //
        // ★ fallback 全部取中性值 0: 物编 AOcr 实测 DataA=15(一~四级恒定)、
        //   DataB=2/3/4/4, 均非零 —— 读得到就不走 fallback, 因此改0 行为不变。
        //   而"物编缺字段"从此暴露成 chance=0/mult=0(暴击不触发/无加成) + 一条
        //   [物编缺字段] 日志, 而不是被手填的 15/1+Level 静默掩盖。
        //   mult 用 Math.Max(...,1f) 兜底: 倍率 0 会把伤害归零, 那是"配置错误"
        //   不该产生的行为, 而 1 倍(不暴击加成)是安全退化。
        float percent = GetLevelFloat("Data", 1, 0f);
        float chance = NativeProcThreshold(percent,State()?.ProcAttempts??1);
        if (Owner.World.ScriptRandom.Stream(3).NextUnit() <= chance)
        {
            if(EnsureState()!=null)EnsureState().ProcAttempts=1;

            // 暴击动画: 注入 critical 标签, 让本次/最近一次挥击切到暴击动作。
            if(!Owner.AnimationProperties.Contains("critical"))
                Owner.AnimationProperties.Add("critical");
            Owner.AnimationRequestVersion++;
            return true;
        }
        else
        {
            if(EnsureState()!=null)EnsureState().ProcAttempts++;
            if(!Owner.AnimationProperties.Contains("critical"))return false;
            // 下一次非暴击攻击清除标签, 避免之后所有攻击都带暴击动作。
            Owner.AnimationProperties.Remove("critical");
            Owner.AnimationRequestVersion++;
        }
        return false;
    }
}
