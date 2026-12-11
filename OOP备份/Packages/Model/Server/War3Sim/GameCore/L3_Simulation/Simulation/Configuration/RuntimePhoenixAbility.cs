using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// 凤凰被动(Aphx/CAbilityPhoenix): 拦截生命耗尽，在同一单位上切换蛋形态并孵化。
/// 蛋被摧毁则停止孵化；显式强制死亡绕过此拦截。
/// 负生命恢复(regenHP<0)由 Health 组件处理并进入生命耗尽分派。
/// </summary>


public sealed class RuntimePhoenixEggBuff : Ability

{
    readonly War3ObjectData _objects;
    public War3ObjectData Objects=>_objects;
    public RuntimePhoenixEggBuff(War3ObjectData objects) { _objects = objects; _isPassiveOverride = true; NativeCommandProviderEmpty = true; }
    public override string Name => "Phoenix Egg";
    // 原版 CAbilityPhoenix(+0x1c0) 的命令提供者是空函数: 凤凰的"变蛋/重生"这条
    // 能力不出现在命令卡上。物编 [Aphx] 段也确实没有 Art / Buttonpos。
    bool _morphPending,_morphPauseApplied,_dismissed;
    public UnitLegacy Summoner { get; private set; }
    internal void SetSummoner(UnitLegacy summoner)=>Summoner=summoner;
    internal static void DismissSummonsOf(UnitLegacy summoner)
    {
        if(summoner?.World==null)return;
        foreach(UnitLegacy unit in summoner.World.Units.ToArray())
        {
            var phoenix=unit.GetAbility<RuntimePhoenixEggBuff>();
            if(!unit.Alive||unit.Removed||phoenix?.Summoner!=summoner)continue;
            // 6210e0 -> 6210a0: suppress egg conversion before life 1 -> 0.
            phoenix._dismissed=true;unit.Life=1;unit.Death.QueueZeroLife019F();
        }
    }


    /// <summary>
    /// 凤凰本体 rawcode(物编 UnitData.slk 实测)。原实现用 "ephx" —— 该 rawcode
    /// 在原版物编里**根本不存在**, 于是 AttachTo 里 data.Get("ephx") 恒为 null、
    /// 重生建出的单位没有物编数据(差异 D-03)。
    /// </summary>
    public const string PhoenixRawcode="hphx";
    /// <summary>凤凰蛋 rawcode(原版蛋形态; "edph" 同样不存在于原版物编)。</summary>
    public const string PhoenixEggRawcode="hpxe";
    /// <summary>凤凰被动技能的 rawcode(原版 AbilityData.slk 的 Aphx 行)。</summary>
    public const string PhoenixAbilityRawcode="Aphx";

    public bool TryInterceptNativeDeath()
    {
        UnitLegacy owner = Owner; World w = owner?.World;
        if(w==null||owner.Removed||!owner.Alive||_dismissed)return false;
        // 604260 accepts an already queued morph without issuing it twice.
        if(_morphPending)return true;
        if(IsDisabled||Level<=0||owner.TypeId.Equals(PhoenixEggRawcode,StringComparison.OrdinalIgnoreCase)
            ||_objects?.Get(PhoenixEggRawcode)==null)return false;
        _morphPending=true;
        owner.CancelOrders();owner.Attack?.Reset();
        owner.AddState(StateModType.InternalPause);_morphPauseApplied=true;
        // 604260 -> 3F1360 submits a morph order on this unit. Defer the
        // host type commit until the effect phase, after the lethal debit.
        War3PhoenixOps.BeginTransition(w,this,owner);
        return true;
    }
    internal void CompleteEggTransition(UnitLegacy unit)
    {
        try
        {
            if(unit.Removed||!unit.Alive)return;
            if(!ET.OpenWC3.Game.UnitFactory.ReplaceType(_objects,unit,PhoenixEggRawcode))
            {unit.Death.Die(null);return;}
            // Stock hpxe shares Phoenix.mdx with hphx. Its egg geometry is
            // Stand Alternate, selected by the ability rather than animProps.
            unit.AnimationProperties.Add("alternate");
            unit.Life=unit.MaxLife;
            AttachTo(unit,_objects,Summoner);
            War3PhoenixOps.BeginHatch(unit.World,this,unit,HatchDuration(_objects));
        }
        finally{_morphPending=false;ReleaseMorphPause();}
    }
    void ReleaseMorphPause()
    {
        if(!_morphPauseApplied)return;
        Owner?.RemoveState(StateModType.InternalPause);_morphPauseApplied=false;
    }
    public override void OnDeath(){_morphPending=false;ReleaseMorphPause();base.OnDeath();}

    /// <summary>
    /// 给凤凰(含孵化重生的凤凰)挂接本被动。
    ///
    /// ★ 原版凤凰在蛋未被摧毁时可无限重生: 本体死亡变蛋、孵化再挂本被动。
    ///   旧实现的重生凤凰不再挂蛋被动, 等于"只给一条命", 与原版不符(D-03)。
    /// </summary>
    public static void AttachTo(UnitLegacy phoenix, War3ObjectData data,UnitLegacy summoner=null)
    {
        if (phoenix == null) return;
        if(phoenix.GetAbility<RuntimePhoenixEggBuff>() is {} existing)
        {if(summoner!=null)existing.Summoner=summoner;return;}
        var buff = new RuntimePhoenixEggBuff(data){Summoner=summoner};
        // ★ 数据绑定必须是**技能**数据, 不能是 hphx 的**单位**数据。
        //   物编 [Aphx] 段是空的(无 Art、无 Buttonpos), 而 [hphx] 单位段带
        //   Art=ReplaceableTextures\CommandButtons\BTNMarkOfFire.blp 与
        //   Buttonpos=0,0 —— 那是"训练/建造菜单里的单位按钮", 不是技能按钮。
        //   旧实现把单位数据绑上来, 命令卡便按单位 Art/Buttonpos 凭空画出一个
        //   火焰图标(槽位 0), 与原版"凤凰火焰不该有命令按钮"不符。
        if (data?.GetAbility(PhoenixAbilityRawcode) is {} abilityData)
            buff.BindObjectData(PhoenixAbilityRawcode, abilityData, 1);
        phoenix.AddAbility(buff);
    }

    /// <summary>
    /// 蛋期(秒)。原版 Bphx 进度条时长读 Aphx 逐级 HeroDur(stock=10), 不是常量;
    /// 缺物编时按 stock 10 秒, 不再是旧的硬编码 3 秒。
    /// </summary>
    public static float HatchDuration(War3ObjectData data)
        => Math.Max(0, RuntimeAbilityNumbers.ReadFloat(
            data?.GetAbility("Aphx"), "HeroDur", 1, 10f));

}
