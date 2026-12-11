using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3;

using static AbilityDataSystem;

// 技能基类 (对标 CAbility/AbstractCAbility)

[EnableClass]
public abstract class Ability
{
    public UnitLegacy Owner;
    public virtual string Name => ObjectData?.GetString("Name",Rawcode)??Rawcode;
    string _rawcode="";
    public string Rawcode
    {
        get=>_rawcode;
        set {if(_rawcode==value)return;string old=_rawcode;_rawcode=value;Owner?.World?.OnAbilityMembershipKeyChanged(this,old);}
    }
    // Opt-in membership family; ordinary abilities do not populate this index.
    public Type MembershipFamily { get; protected set; }
    // Game.dll UnitMakeAbilityPermanent changes CAbility +38 on this instance.
    // Negative values are valid; Morph preserves only a positive count.
    public int PermanentReferenceCount { get; internal set; }
    // CAbility +f0 is independent of explicit permanent references and item flags.
    public virtual bool IntrinsicMorphPersistence => false;
    // CAbility +198: Hex/Polymorph effects, independent of visual form changes.
    public virtual bool IsPolymorphEffect => false;
    // Spell Book 动态创建的子技能记录其容器。子技能仍参与模拟/JASS，
    // 但命令卡只显示容器本身，避免把隐藏被动和内部技能摊到主面板。
    internal EntityRef<UnitAbilityMember> Member;
    int _commandInstanceIdFallback;
    long _attachmentVersionFallback, _initializedAttachmentVersionFallback, _lastTickStepFallback;

    public int CommandInstanceId
    {
        get => Member.Entity is { } m1 ? m1.CommandInstanceId : _commandInstanceIdFallback;
        internal set { if (Member.Entity is { } m1) m1.CommandInstanceId = value; else _commandInstanceIdFallback = value; }
    }
    // Registration is independent of command-card identity. Removal cancels
    // pending dispatch; reattaching the same object creates a new registration.
    internal AbilityContainer? AttachedContainer;
    internal long AttachmentVersion
    {
        get => Member.Entity is { } m2 ? m2.AttachmentVersion : _attachmentVersionFallback;
        set { if (Member.Entity is { } m2) m2.AttachmentVersion = value; else _attachmentVersionFallback = value; }
    }
    internal long InitializedAttachmentVersion
    {
        get => Member.Entity is { } m3 ? m3.InitializedAttachmentVersion : _initializedAttachmentVersionFallback;
        set { if (Member.Entity is { } m3) m3.InitializedAttachmentVersion = value; else _initializedAttachmentVersionFallback = value; }
    }
    internal long LastTickStep
    {
        get => Member.Entity is { } m4 ? m4.LastTickStep : _lastTickStepFallback;
        set { if (Member.Entity is { } m4) m4.LastTickStep = value; else _lastTickStepFallback = value; }
    }
    internal AbilityContainer.CombatAlarmLink CombatAlarmNext;
    int _scriptHideCountFallback;
    internal int ScriptHideCount
    {
        get => Member.Entity is { } hide ? hide.ScriptHideCount : _scriptHideCountFallback;
        set { if (Member.Entity is { } hide) hide.ScriptHideCount = value; else _scriptHideCountFallback = value; }
    }
    public bool HiddenFromCommandCard => ScriptHideCount > 0;
    /// <summary>
    /// 该技能类在原版 **没有命令按钮** —— 对标 `CAbility::+0x1c0` 的命令提供者是
    /// 语义空函数(`ret N`)。这是**类级事实**, 不随物编 `code`/`Art`/`Buttonpos` 变化:
    /// 原版构造 `+0x1c0` UI 记录时不填图标与坐标, 命令卡因此不会出现该格。
    ///
    /// ★ 为什么必须在类上声明而不是查物编 code 表: 项目的空提供者表按
    ///   <c>ResolveBaseCode(ObjectData)</c> 查 FourCC, 一旦某个技能实例的
    ///   `ObjectData` 被错绑成单位数据(该数据没有 `code` 字段, 回落成单位 rawcode),
    ///   查表就静默落空, 于是单位自带的 `Art`/`Buttonpos` 被当成技能 UI 画出来 ——
    ///   凤凰(Aphx)正是这样在命令卡上多出一个 BTNMarkOfFire 图标的。
    /// </summary>
    public virtual bool NativeCommandProviderEmpty { get; protected set; }

    public string ContainerRawcode { get; set; } = "";
    public Ability ContainerAbility { get; set; }
    /// <summary>
    /// 该能力由**哪个物品**授予; null = 单位自身的能力(英雄技能/普通单位的原生技能)。
    ///
    /// ★ 类型是 object 而不是具体物品引用: Sim 层(本文件所在的 Src)不反向依赖
    ///   Jass 宿主层的物品句柄类型, 而"判断有没有来源物 / 是不是这个物品"
    ///   只需要引用相等就够了。
    ///
    /// ★ 为什么不能用布尔: 旧字段 <c>GrantedByItem</c>(bool) 的字段名是"由物品授予",
    ///   可赋值点只在装配路径的被动分支(主动分支在那之前就被 continue 掉了),
    ///   于是它的真实含义<b>退化成"被动物品能力"</b>。后人按字段名去理解必然改错 ——
    ///   这是"回退-修复-回退三十轮"的人因根源。改为记录来源物本身之后,
    ///   命令卡/学习页/AI 一律只问"有没有来源物", 与"是主动还是被动"彻底解耦,
    ///   结构上不可能再出现两边判定不一致。
    /// </summary>
    public object SourceItem { get; set; }
    public bool GrantedByItem => SourceItem != null;
    public IRuntimeObjectData ObjectData { get; internal set; }
    public string DisplayName => ObjectData?.GetString("Name",
        ObjectData.GetString("EditorName", Name)) ?? Name;
    public string OrderId;
    public string Hotkey = "";
    float _cooldownFallback, _cdRemainingFallback, _manaCostFallback;
    public float Cooldown
    {
        get => Member.Entity is { } cd ? cd.Cooldown : _cooldownFallback;
        set { if (Member.Entity is { } cd) cd.Cooldown = value; else _cooldownFallback = value; }
    }
    public float CdRemaining
    {
        get => Member.Entity is { } cd ? cd.CooldownRemaining : _cdRemainingFallback;
        set { if (Member.Entity is { } cd) cd.CooldownRemaining = value; else _cdRemainingFallback = value; }
    }
    public float ManaCost
    {
        get => Member.Entity is { } cd ? cd.ManaCost : _manaCostFallback;
        set { if (Member.Entity is { } cd) cd.ManaCost = value; else _manaCostFallback = value; }
    }
    public float CastRange = float.PositiveInfinity;
    // 物编 Targets/targs/atar 的逐级目标规则。专用技能仍可叠加自己的
    // 语义校验，但不能绕过地图配置中的 self/notself、阵营和单位分类。
    public TargetFlags ConfiguredTargets { get; internal set; }
    public bool HasConfiguredTargets { get; internal set; }
    public float ConfiguredAreaOfEffect { get; internal set; }
    public IReadOnlyList<string> BuffRawcodes { get; internal set; } = Array.Empty<string>();
    public IReadOnlyList<string> CasterArts { get; internal set; } = Array.Empty<string>();
    public IReadOnlyList<string> TargetArts { get; internal set; } = Array.Empty<string>();
    // Persistent attachments can have independent lifecycles (Sphere orbs).
    public IReadOnlyList<string> LightningEffects { get; internal set; } = Array.Empty<string>();
    public virtual bool HasPersistentTargetArts { get; protected set; }
    internal void SetPersistentTargetArts(bool v)=>HasPersistentTargetArts=v;
    public bool HasPersistentCasterArts { get; protected set; }
    public IReadOnlyList<string> CasterAttachments { get; internal set; }
        = new[] { "origin" };
    public IReadOnlyList<string> TargetAttachments { get; internal set; }
        = new[] { "origin" };
    public IReadOnlyList<string> EffectAttachments { get; internal set; }
        = new[] { "origin" };
    public IReadOnlyList<string> SpecialAttachments { get; internal set; }
        = new[] { "origin" };
    public IReadOnlyList<string> SpecialArts { get; internal set; } = Array.Empty<string>();
    public IReadOnlyList<string> EffectArts { get; internal set; } = Array.Empty<string>();
    public IReadOnlyList<string> AreaEffectArts { get; internal set; } = Array.Empty<string>();
    public virtual IReadOnlyList<string> RuntimePreloadArts => Array.Empty<string>();
    /// <summary>
    /// 佩戴特效: 被动的**物品**技能(物编 item=1)配了 Specialart 和 Specialattach
    /// 时, 该模型在装备期间常驻挂在持有者的 Specialattach 上(原版法球球体),
    /// 卸下/丢弃后随技能移除而消失。主动技能即使配了 Specialart 也只在施放时
    /// 由 SpawnSpecialArts 生成一次, 因此这里用「物品 + 被动 + 显式挂点」判定,
    /// 不写死任何法球 rawcode: 商店球、战役球和地图自制球走同一条配置。
    /// </summary>
    public bool HasPersistentSpecialArts { get; internal set; }
    public string MissileArt { get; internal set; } = "";
    public float MissileSpeed { get; internal set; }
    public float MissileArc { get; internal set; }
    public bool MissileHoming { get; internal set; } = true;
    internal string _castAnimationPrimaryTag = "Spell";
    internal IReadOnlyList<string> _castAnimationSecondaryTags = Array.Empty<string>();
    internal bool _castAnimationOverridden;
    public string CastAnimationPrimaryTag => _castAnimationPrimaryTag;
    public IReadOnlyList<string> CastAnimationSecondaryTags => _castAnimationSecondaryTags;
    protected void OverrideCastAnimation(string primary, IReadOnlyList<string> secondary)
    {
        _castAnimationOverridden = true;
        _castAnimationPrimaryTag = primary;
        _castAnimationSecondaryTags = secondary;
    }
    public string CasterAttachment { get; internal set; } = "origin";
    public string TargetAttachment { get; internal set; } = "origin";
    public string EffectAttachment { get; internal set; } = "origin";
    public string SpecialAttachment { get; internal set; } = "origin";

    // 技能等级/学习 (对标 CLevelingAbility + CAbilityHero 技能点)
    public int Level = 1;          // 0 = 未学(仅 Learnable 技能起始为 0)
    public int ReactionNextTick;
    public int MaxLevel = 1;
    public bool Learnable = false; // 需消耗技能点学习
    // DOO 预放单位可以指定自动施法默认开启。具体自动施法行为仍由支持该模式的
    // 技能消费此状态；普通技能保留该值但不会因此自行施放。
    // 打开开关等价于 Game.dll OnAutoCastOn 踢 0xd01c2: 立即排一次扫描。
    bool _autoCastActive;
    public bool AutoCastActive
    {
        get=>_autoCastActive;
        set
        {
            if(_autoCastActive==value)return;
            _autoCastActive=value;
            if(value)NextAutoCastScan=0f;
        }
    }
    // Game.dll FUN_6f412170 自续定时器: 扫描无果/不可施放重臂 3s(槽+0x468),
    // 成功施法重臂 max(前后摇+技能冷却,1s)(槽+0x3e0/+0x46c)。
    internal float NextAutoCastScan;
    internal const float AutoCastIdleRetrySeconds=3f;
    internal const float AutoCastPostCastMinSeconds=1f;
    public virtual bool SupportsAutoCast => false;
    // A live modifier may suspend construction without pausing the unit's
    // whole update loop (the modifier must still tick and expire).
    public bool PausesConstruction { get; protected set; }
    // Combat autocasts may temporarily preempt movement/attack orders and resume them
    // after the cast. Worker maintenance abilities override this to remain idle-only.
    public virtual bool AutoCastPreemptsOrders { get; protected set; } = true;
    // 返回自动施法订单的目标。攻击法球只消费 AutoCastActive，不需要主动找目标。
    public virtual bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;
        point=default;
        return false;
    }
    // Command semantics come from the native ability type, never its artwork.
    // RefreshLevelData updates this cached trait on binding and runtime edits.
    internal bool _nativePassive;
    public virtual bool IsPassive => _nativePassive;
    public bool Ultimate = false;  // 终极技能(需英雄 6 级)
    public Type Prereq;            // 前置技能类型(学本技能需先学过 Prereq 且达指定等级)
    public int PrereqLevel = 1;    // 前置所需等级
    // 3fa3b0 reads the first reqLevel from metadata; absent metadata returns 1.
    // This is not RequiredHeroLevel(rank), which clamps and adds level skips.



    // Order and spelling of the unlevelled names; the levelled lookup appends the
    // level index through War3FieldNames, matching the previous interpolation.


    // 禁用: 按原因的位掩码, 全部清除才可用 (对标 AbstractCAbility.disabled)
    internal int _disabled;
    public bool IsDisabled => _disabled != 0;
    public bool HasDispelSourceLevel => AbilityDataSystem.HasDispelSourceLevel(this);
    public void AdjustScriptVisibility(bool hide) => AbilityDataSystem.AdjustScriptVisibility(this, hide);
    public void SetLevel(int target, int maxLevel) => AbilityDataSystem.SetLevel(this, target, maxLevel);
    internal void TickCooldown(float dt) => AbilityDataSystem.TickCooldown(this, dt);
    public static bool TryBlockIncomingSpell(UnitLegacy target, Ability incoming, System.Collections.Generic.IReadOnlyList<Ability> candidates)
        => AbilitySystem.TryBlockIncomingSpell(target, incoming, candidates);
    public int RequiredHeroLevel(int forLevel) => AbilityDataSystem.RequiredHeroLevel(this, forLevel);
    public bool IsDisabledExcept(AbilityDisableType ignored) => AbilityDataSystem.IsDisabledExcept(this, ignored);
    public void Disable(AbilityDisableType t) => AbilityDataSystem.Disable(this, t);
    public void Enable(AbilityDisableType t) => AbilityDataSystem.Enable(this, t);
    public void SetTechTreeLocked(bool locked) => AbilityDataSystem.SetTechTreeLocked(this, locked);

    public bool IsTechTreeLocked { get; internal set; }
    public bool IsPlayerUnavailable => (_disabled & (int)AbilityDisableType.PlayerAvailability) != 0;
    // Player prohibition and research requirements independently stop passive dispatch.
    public bool IsRuntimeLocked => IsTechTreeLocked || IsPlayerUnavailable
        ||(_disabled&(int)AbilityDisableType.Illusion)!=0;


    public virtual void OnDisabledStateChanged() { }


    // ---- 生命周期钩子 (对标 CAbility) ----
    public virtual void OnAdd() { }
    public virtual void OnRemove() { }
    public virtual void OnSpawn() { }   // 单位加入世界时(Owner.World 就绪), 适合需要 World 的初始化
    // 等级变化逐级触发 (对标 vtable +0x2e4 升级/+0x2e8 降级, SetUnitAbilityLevel 逐级调用)
    public virtual void OnLevelUp() { }
    public virtual void OnLevelDown() { }
    // 设置等级(逐级走 OnLevelUp/OnLevelDown, 对标 SetUnitAbilityLevel 循环调虚函数)

    // Independent native timers can remain active while unit control is paused.
    public virtual bool TickRunsWhilePaused=>false;
    bool _frameTickOverriddenFallback;
    internal bool FrameTickOverridden
    {
        get => Member.Entity is { } ft ? ft.FrameTickOverridden : _frameTickOverriddenFallback;
        set { if (Member.Entity is { } ft) ft.FrameTickOverridden = value; else _frameTickOverriddenFallback = value; }
    }
    public virtual void OnTick(float dt)
        =>AbilityDispatch.Tick(this,dt);
    // Cooldown has its own native timer; control suspension must not run the
    // rest of a spell's periodic effects just to advance that timer.

    public virtual void OnDeath()=>AbilityDispatch.OnDeath(this);
    // Game.dll 470310 probes tiers 1..4 before committing life exhaustion.
    // 单位开始普攻或法术生效时广播给同单位技能。永久隐身用它只移除
    // 自己贡献的 Invisible 计数，Spell Book 用它同步内部技能冷却。
    public virtual void OnOwnerActionStarted() { }
    public virtual void OnOwnerAbilityCast(Ability ability) { }

    // CAbilitySpell +3C4=41DC30: magic effect and forward cast direction.
    // 目标单位在 SpellEffect 事件已发出、实际效果结算前获得一次拦截机会。
    // Spell Shield 用它消费冷却并阻止敌方法术；JASS 仍能观察到施法事件。
    public virtual bool TryBlockIncomingAbility(Ability ability) => false;
    public int IncomingSpellBlockPriority { get; protected set; } = 0x32;
    public bool ChecksSpellBlockOnImpact { get; protected set; }

    // 激活校验 + 施放 (对标 checkCanUse + begin)
    public virtual bool CheckCanUse(UnitLegacy target, Vec2 point)
        => AbilityDispatch.CheckCanUse(this,target,point);

    // Explicit order admission can differ from the command button's current direction.
    public virtual bool CheckCanUse(UnitLegacy target, Vec2 point, int orderId)
        => AbilityDispatch.CheckCanUse(this,target,point,orderId);
    public virtual bool ProvidesResistantSkin=>false;
    public bool IgnoresNativeMagicTargetRules=>false;
    public virtual int NativeChannelTargetOptions=>0;
    protected bool _isPassiveOverride;
    protected bool _intrinsicMorphPersistence;
    protected int _incomingDamagePriority=1;
    public virtual bool UsesCastOrderTiming=>true;
    public virtual bool IsCastReady(UnitLegacy target)=>true;
    public virtual (float Point,float Recovery) PrepareCastTiming(UnitLegacy target)=>(CdRemaining,0);
    public virtual bool CanInterruptCastPoint=>true;
    public virtual bool HasOrderBehavior=>false;
    public virtual bool IsAttackLaunchModifier=>false;
    public virtual int AttackEffectPriority=>0;
    public virtual bool StopsAttackEffectSelection=>true;
    public virtual void PrepareAttack(UnitLegacy target,Weapon weapon=default) { }
    public virtual COrder CreateBehavior(UnitLegacy target,Vec2 point,int id)=>null;

    // Use this shared admission entry for UI, orders and AI. Skill overrides
    // remain responsible for their specific health, class and target-mode rules.

    public virtual bool CheckConfiguredTarget(UnitLegacy target)
        => target == null
            || NativeSpellTargetRules.Matches(this,target)
                &&TargetRules.Matches(Owner, target, ConfiguredTargets, useHeroSpellRules:true);
    public virtual bool CheckCanTarget(UnitLegacy target, Vec2 point) => true;
    // Immediate (no-target) order admission, applied before the order is queued.
    // Native targetless abilities resolve their own target at order time and
    // reject the order when nothing eligible exists (Aast 6f3df6e0 -> 0xdd).
    public virtual bool CheckCanTargetDestructable(object target, Vec2 point) => false;
    public virtual AbilityTargetMode TargetMode => AbilityTargetMode.Any;
    // Some immediate orders (Cannibalize) search their own internal target.
    // Approach that unit without changing the spell's public/event target kind.
    public virtual UnitLegacy ResolveCastApproachTarget(UnitLegacy target, Vec2 point) => target;
    // Widget spells can approach the target's body without changing the order/event point.
    public virtual Vec2 ResolveCastApproachPoint(object destructable, Vec2 point, Vec2 source) => point;
    public virtual float ExpectedChannelDuration => 0f;
    // Repeated physical work uses the model's natural cycle during the channel.
    public virtual bool RepeatsChannelAnimation => false;



    internal bool _castPhaseStarted;
    internal bool _castPreparationNotified;
    internal int _castSequence;
    public bool IsCasting { get; internal set; }
    public bool IsChanneling { get; internal set; }
    public UnitLegacy ChannelTarget { get; protected set; }
    internal UnitLegacy _castTarget;
    internal object _castTargetDestructable;
    internal object _castTargetItem;
    public UnitLegacy CastTarget => _castTarget;
    public object CastTargetDestructable => _castTargetDestructable;
    public Vec2 CastPoint { get; internal set; }

    // 同步施法入口供触发器/测试使用。正常订单会拆成 StartCast + CompleteCast，
    // 在 UnitData.castpt 结束后才进入 CAST/EFFECT 阶段。


    // Orders capture the requested direction before entering the queue. A later
    // type change must not turn an old forward morph into a reverse morph.
    public virtual int ResolveCastOrderId(int requested) => requested;
    public virtual bool CheckCastOrder(int orderId) => true;
    public int CastOrderId { get; internal set; }
    // Native idle autocast sets bit200000 for the issued request, separately
    // from the bit80000 toggle. Preserve it through effect even if toggled off.
    public bool IsAutomaticCastRequest { get; internal set; }












    public bool CompleteCast(bool deferFinish = false) => AbilitySystem.CompleteCast(this, deferFinish);

    // 施法阶段钩子 (对标 fireSpellEvents 各阶段): Channel=吟唱, Effect=效果生效
    protected virtual bool EffectEventBeforePayment => false;
    internal bool EffectBeforePaymentAccess => EffectEventBeforePayment;
    protected virtual bool SpawnSpecialArtsOnCast => true;
    internal bool SpawnSpecialArtsOnCastAccess => SpawnSpecialArtsOnCast;
    protected virtual bool SpawnTargetArtsOnCast => true;
    internal bool SpawnTargetArtsOnCastAccess => SpawnTargetArtsOnCast;

    // Presentation for successful instant item children that bypass Begin/CompleteCast.
    // Do not synthesize spell events, costs, orders or cooldowns for permanent bonuses.


    protected virtual float ObjectDataArtLifeSpan => 1f;
    internal float ObjectDataArtLifeSpanAccess => ObjectDataArtLifeSpan;
    public void PlayInstantItemEffect(UnitLegacy target, Vec2 point) => AbilitySystem.PlayInstantItemEffect(this, target, point);
    internal void SpawnAttachedArts(IReadOnlyList<string> arts, UnitLegacy target, IReadOnlyList<string> attachments,
        IReadOnlyList<string> exclude = null, string excludeAttachment = null)
        => AbilitySystem.SpawnAttachedArts(this, arts, target, attachments, exclude, excludeAttachment);
    protected void SpawnAttachedArt(string art, UnitLegacy target, IReadOnlyList<string> attachments, float lifeSpan)
        => AbilitySystem.SpawnAttachedArt(this, art, target, attachments, lifeSpan);
    internal void SpawnSpecialArts(UnitLegacy target) => AbilitySystem.SpawnSpecialArts(this, target);
    protected UnitLegacy ResolveSpecialArtTarget(string art, UnitLegacy target) => AbilitySystem.ResolveSpecialArtTarget(this, art, target);
    internal void SpawnPointArts(IReadOnlyList<string> arts, Vec2 point, IReadOnlyList<string> exclude = null)
        => AbilitySystem.SpawnPointArts(this, arts, point, exclude);
    public void OnChannel(UnitLegacy target, Vec2 point) { }
    public virtual void OnEffect(UnitLegacy target, Vec2 point) { }
    public virtual void OnEffectDestructable(object target, Vec2 point)
        => OnEffect(null,point);







    // Blizzard 的 BlinkCaster 资源明确表示施法者位置。若按通用 unit-target
    // 规则挂到目标身上，Blink Strike / Phantom Strike / Reality Rift 会反向闪烁。









    protected virtual void OnCastFinished(bool interrupted, bool successful) { }
    internal void InvokeOnCastFinished(bool interrupted, bool successful) => OnCastFinished(interrupted, successful);
    // 对标 Java CAbility 钩子
    public void OnCancelFromQueue() { }   // 从订单队列取消(引导中断退蓝等)
    public virtual void OnSetUnitType() { }        // 单位变形后技能重挂(德鲁伊变身)
    public virtual bool CheckBeforeQueue(UnitLegacy target, Vec2 point, int orderId)
        => CheckBeforeQueue(target, point);
    public virtual bool CheckBeforeQueue(UnitLegacy target, Vec2 point) => true;  // 入队前响应(autocast 切换不真正入队返回 false)
    // 扣蓝(对标 chargeMana): 默认在 Begin 扣; 重写可做不足检查/减免

    // 67dc40: immediate observers (1), then fixed priority buckets (2..8).
    // Custom host observers retain the immediate callback by default.
    public virtual int IncomingDamagePriority=>_incomingDamagePriority;
    public virtual bool ApplyIncomingDamage(ref DamageData d)
    { ModifyIncomingDamage(ref d);return false; }
    public virtual void ModifyIncomingDamage(ref DamageData d) { }                         // 5a 入伤修改
    public virtual void ModifyNativeDamagePacket(ref DamageData d) { } // before type/ethereal amplification
    public virtual float ModifyFinalDamage(float trueDamage, ref DamageData d) => trueDamage; // 5d 终伤修改
    public virtual void OnDamaged(ref DamageData d, float dealt) { }                        // 5e 受击(荆棘/冰甲)
    public virtual void OnCombatAlarm(UnitLegacy attacker, UnitLegacy protectedUnit) { }
    public virtual bool ReceivesPlayerCombatAlarm => false;
    // Native Web +450 rejects ability traits +18c or +19c, not all stuns.
    public virtual bool BlocksWebAutoCast => false;


    public bool CheckCastAvailability() => AbilitySystem.CheckCastAvailability(this);
    public SpellTargetSnapshot ToSpellTargetSnapshot() => AbilitySystem.ToSpellTargetSnapshot(this);
    public bool CheckTarget(UnitLegacy target, Vec2 point) => AbilitySystem.CheckTarget(this, target, point);
    public EventTargetKind ResolveTargetKind(UnitLegacy target, Vec2 point) => AbilitySystem.ResolveTargetKind(this, target, point);
    public void Begin(UnitLegacy target, Vec2 point) => AbilitySystem.Begin(this, target, point);
    public void StartCast(UnitLegacy target, Vec2 point, int orderId = 0, bool automatic = false) => AbilitySystem.StartCast(this, target, point, orderId, automatic);
    public void StartCastDestructable(object target, Vec2 point) => AbilitySystem.StartCastDestructable(this, target, point);
    public void BeginItem(object target, Vec2 point) => AbilitySystem.BeginItem(this, target, point);
    public void CompleteCastRecovery() => AbilitySystem.CompleteCastRecovery(this);
    public void FinishChannel(bool interrupted) => AbilitySystem.FinishChannel(this, interrupted);
    public void CancelCast() => AbilitySystem.CancelCast(this);

    internal void StartCastCore(UnitLegacy target, object destructableTarget, Vec2 point, int orderId = 0, bool automatic = false, object itemTarget = null)
        => AbilitySystem.StartCastCore(this, target, destructableTarget, point, orderId, automatic, itemTarget);
    void NotifyCastPreparation() => AbilitySystem.NotifyCastPreparation(this);
    public bool BeginCastPhase() => AbilitySystem.BeginCastPhase(this);
    internal void FinishCast(bool interrupted, bool successful) => AbilitySystem.FinishCast(this, interrupted, successful);



    public void BindObjectData(string rawcode, IRuntimeObjectData data, int initialLevel = 1, bool learnable = false)
        => AbilityDataSystem.BindObjectData(this, rawcode, data, initialLevel, learnable);
    public void RefreshRuntimeObjectData(IRuntimeObjectData data) => AbilityDataSystem.RefreshRuntimeObjectData(this, data);
    public string GetLevelString(string field, int dataPointer = 0, string fallback = "")
        => AbilityDataSystem.GetLevelString(this, field, dataPointer, fallback);
    public float GetLevelFloat(string field, int dataPointer = 0, float fallback = 0f)
        => AbilityDataSystem.GetLevelFloat(this, field, dataPointer, fallback);
    protected float GetLevelFloatAt(string field, int level, int dataPointer = 0, float fallback = 0f)
        => AbilityDataSystem.GetLevelFloatAt(this, field, level, dataPointer, fallback);
    public int GetLevelInt(string field, int dataPointer = 0, int fallback = 0)
        => AbilityDataSystem.GetLevelInt(this, field, dataPointer, fallback);
}
