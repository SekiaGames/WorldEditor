using System;
using ET.StandalonePathing.Combat;

namespace ET.OpenWC3;

public readonly struct AttackMissileProfile
{
    public readonly string Art;
    public readonly float Speed;
    public readonly float Arc;

    public AttackMissileProfile(string Art, float Speed, float Arc)
    {
        this.Art = Art;
        this.Speed = Speed;
        this.Arc = Arc;
    }
}
public readonly struct AttackTiming
{
    public readonly float Cooldown;
    public readonly float DamagePoint;
    public readonly float Backswing;

    public AttackTiming(float Cooldown, float DamagePoint, float Backswing)
    {
        this.Cooldown = Cooldown;
        this.DamagePoint = DamagePoint;
        this.Backswing = Backswing;
    }
}

// 武器 (对标 CUnitAttack): 一个单位可有多把, 各自类型/伤害/射程/可打目标


public partial struct Weapon
{
    public bool Present;
    public Weapon() { }
    public Weapon ShallowCopy() => this;

    public int Slot = 1;
    public bool Enabled = true;
    public bool ShowUI = true;
    public bool RootDisabled;
    public string Name = "武器";
    public AttackType AttackType = AttackType.Normal;
    public WeaponType WeaponType = WeaponType.Melee;
    internal int? _nativeWeaponType;
    public int NativeWeaponType=>_nativeWeaponType??(WeaponType==WeaponType.Melee?1:Kind switch
    {MissileKind.Splash=>CanTargetTrees?3:5,MissileKind.Bounce=>6,
        MissileKind.Line=>CanTargetTrees?8:7,_=>2});
    // Native 689580 parser and 476f80 release switch: these ids are NOT
    // either the project WeaponType enum or the JASS weapon sound enum.


    public bool IsRanged=>NativeWeaponType is >=2 and <=8;
    // Silence/Cloud use independent normal, ranged (including instant), and
    // none/tree/wall/debris attack counters. Zero preserves programmatic weapons.
    public int AttackDisableCategory;
    public int EffectiveAttackDisableCategory=>AttackDisableCategory!=0
        ?AttackDisableCategory:WeaponType==WeaponType.Missile?2:1;
    // UnitWeapons.weapTp 的 artillery/aline 行为位；它与 AttackType.Siege
    // 是两套独立配置，只有前者允许武器直接攻击树木。
    public bool CanTargetTrees;
    public int DamageBase = 20;
    public int DamageDice = 1;      // N 个骰子
    public int DamageSides = 1;     // 每骰 S 面
    // Per-weapon additive ability damage, separate from base/technology and
    // item bonuses. Roar stores an integer contribution for each weapon.
    public int AbilityDamageBonus;
    public bool PercentDamageBonusExcluded;
    public float BaseCooldown = 1.5f;
    public float Range = 128f;
    public float TechRangeBonus;
    // Native Ensnare also excludes instant weapons and none/tree/wall/debris-only targets.
    public bool EnsnareRangeExcluded;
    public float EffectiveRange=>Range+TechRangeBonus;
    public float RangeMotionBuffer = 250f; // 攻击释放与冷却追击允许目标移动的射程缓冲 (UnitWeapons.slk RngBuff)
    public float MinimumRange = 0f;
    public float DamagePoint = 0.4f;
    public float Backswing = 0.3f;



    public bool MissileHoming = true;
    public bool HasSplashRings;
    public float SplashFullRadius,SplashMediumRadius,SplashSmallRadius;
    public float SplashMediumFactor=.5f,SplashSmallFactor=.25f;
    public float EffectiveSplashRadius=>HasSplashRings?Math.Max(SplashFullRadius,Math.Max(SplashMediumRadius,SplashSmallRadius)):SplashRadius;

    public float MissileSpeed = 900f;               // 投射物飞行速度(仅 Missile)
    public string MissileArt = "";                  // MDX/MDL 路径（表现层按资源类型渲染）
    public float MissileLaunchX = 0f;                // UnitData launchX（相对单位朝向的侧向偏移）
    public float MissileLaunchY = 0f;                // UnitData launchY（相对单位朝向的前向偏移）
    public float MissileLaunchZ = 75f;              // 发射高度（单位局部 Z）
    public float MissileImpactZ = 75f;              // 命中高度（目标局部 Z）
    public TargetFlags Targets = TargetFlags.Ground | TargetFlags.Air;
    // Ancient Protector exposes both attacks in UnitWeapons.  The untagged
    // attack belongs to the uprooted form and attack 2 to rooted/Alternate.
    public string RequiredAnimationProperty = "";
    public string ForbiddenAnimationProperty = "";

    // 弹道细化 (对标 CUnitAttackMissileSplash/Bounce/Line)
    public MissileKind Kind = MissileKind.Single;
    float _splashRadius=150f;
    public float SplashRadius {get=>_splashRadius;set{_splashRadius=value;HasSplashRings=false;}}   // 溅射范围
    public float SplashFactor = 0.5f;   // 溅射范围内次要目标伤害系数
    public int BounceCount = 3;         // 总目标数，包含主目标
    public int TechBounceCountBonus;
    public int EffectiveBounceCount=>Math.Max(1,BounceCount+TechBounceCountBonus);
    public float BounceLoss = 0.3f;     // 每跳伤害衰减 (对标 damageLossFactor)
    public float LineWidth = 80f;       // 直线穿刺宽度
    public float SpillDistance;
    public float TechSpillDistanceBonus;
    public float EffectiveSpillDistance=>Math.Max(0,SpillDistance+TechSpillDistanceBonus);
    public TargetFlags SpillTargets;
    public float ArcHeight = 0f;        // UnitWeapons Missilearc：弧高比例，峰值高度=比例×本段航程
    public WeaponSound Sound = WeaponSound.Whoknows;  // 武器声音类型 (命中音效/事件)

    // 掷伤害 (对标 roll): base + Σ(1..sides) + bonus



    // 完整目标合法性由 UnitLegacy.CanBeTargetedBy 判定；WeaponSystem 会传入攻击者。



}
