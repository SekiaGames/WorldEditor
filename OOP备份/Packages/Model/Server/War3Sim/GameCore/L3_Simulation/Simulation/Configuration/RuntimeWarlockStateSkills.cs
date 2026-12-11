using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// 第 3 步 · 批次 1：术士/状态类技能（`AS*` 组）+ 灵魂链接/影遁等。
///
/// 口径说明（走查报告的高估已修正）:
///   物品技能走**三条独立路径**，不经 `RuntimeAbilityFactory.Specialize`:
///     ① `ItemBonusReader` —— 装备常驻被动（8 个 code）
///     ② `UseItem`/`TryExecutePermanentItemAbility` —— 主动消耗（13 个 code）
///     ③ `ItemFigurineBaseCodes` —— 物品召唤雕像
///   因此报告里的"556 条未实现"实际是 **275 条**（三路合并覆盖 524/799 = 65.6%）。
///   本批落地的是其中**确实无任何实现**的部分，参数全部取自 AbilityData.slk 实测。
///
/// 本批覆盖（物编真值均已核对）:
///   ASpl/ASpp 灵魂链接   DataA=0.5 分摊比例 DataB=4(≤4人) Dur=75 Area=500/1400
///   ANsu 潜水(鱼人)      DataA=形态 rawcode Dur=0.6~0.7 UnitID=nmys/nnrs/nsbs
///   AShm 影遁            DataA=1.5 隐入阈值 DataB=2.5 DataC=0.5
///   ASpo 慢性毒药        DataA=4 dps DataB=0.5 移速 DataC=0.25 攻速 Dur=5
///   ASoa 蛛网攻击        DataA=3 Dur=1
///   ASal 掠夺            DataA=0.5 反资源比例 DataB=1
///   ASod/ASPd 产骷髅/产蜘蛛 DataA=数量 DataB=单位 rawcode
///   ASla 睡眠            已有 `RuntimeSleepAbility`，此处只做接线说明
/// </summary>

#region 灵魂链接 Spirit Link (ASpl / ASpp)
/// <summary>
/// 灵魂链接：把 DataB(≤4) 个友军的伤害按 DataA 比例**分摊**承受。
///
/// 物编实测:
///   ASpl (英雄版) Cool=0 Cost=75 Rng=750 Area=500 Dur=75 DataA=0.5 DataB=4
///   ASpp (符文版) Area=1400 Rng=1400 DataA=0.5 DataB=50(上限更大) Dur=75
///
/// DataA is the transferred fraction. The native Bspl damage callback shares
/// this fraction across allied Bspl holders, including the original victim.
/// </summary>


public sealed class RuntimeSpiritLinkAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float TransferredDamageFraction { get; private set; }
    public int MaxLinkedUnits { get; private set; }
    public float LinkDuration { get; private set; }
    public float HeroLinkDuration { get; private set; }
    public string LinkBuffRawcode { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshSpiritLinkData()
    {
        int level=Math.Max(1,Level);
        TransferredDamageFraction=Math.Clamp(
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0),0f,1f);
        // 物编 Aspl 实测 DataB=4(链接单位数上限, 非零) -> 中性化行为不变。
        // 计数语义用 1: 0 会让"可链接目标数为 0", 技能直接无效果且难归因;
        // 1 是最小可用值, 且伴随 [物编缺字段] 日志指出真实问题。
        MaxLinkedUnits=Math.Max(1,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,1));
        LinkDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroLinkDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,0));
        string buff=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level);
        LinkBuffRawcode=string.IsNullOrWhiteSpace(buff)||buff=="-"
            ?"":buff.Length>4?buff[..4]:buff;
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Air|TargetFlags.Ground
                |TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive
                |TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshSpiritLinkData();
    public override void OnLevelDown()=>RefreshSpiritLinkData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.Removed&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null)return false;
        World world=Owner.World;
        var candidates=world.RentUnitList();
        var recipients=world.RentUnitList();
        try
        {
            world.CollectNearbyUnits(Owner.Pos,CastRange+Owner.CollisionSize+world.MaximumSpatialCollisionSize,candidates);
            float bestDistance=float.PositiveInfinity;
            foreach(UnitLegacy unit in candidates)
            {
                float distance=Owner.DistanceTo(unit);
                if(distance>CastRange||!CheckCanUse(unit,unit.Pos)
                    ||unit.Abilities.Get<RuntimeSpiritLinkBuff>()!=null)continue;
                // A worse-ranked candidate cannot change the answer.
                if(target!=null&&(target.IsHero&&!unit.IsHero
                    ||target.IsHero==unit.IsHero&&(distance>bestDistance
                        ||distance==bestDistance&&unit.SimulationId>=target.SimulationId)))continue;
                recipients.Clear();CollectRecipients(unit,recipients);
                if(recipients.Count<=1)continue;
                bool fighting=false;
                foreach(UnitLegacy ally in recipients)
                    if(ally.CurrentTarget() is {Alive:true} enemy&&world.AreEnemies(ally,enemy))
                    {fighting=true;break;}
                if(!fighting)continue;
                target=unit;bestDistance=distance;
            }
        }
        finally {world.ReturnUnitList(recipients);world.ReturnUnitList(candidates);}
        point=target?.Pos??default;
        return target!=null;
    }

    void CollectRecipients(UnitLegacy target,List<UnitLegacy> results)
    {
        World world=Owner.World;
        var candidates=world.RentUnitList();
        try
        {
            world.CollectNearbyUnits(target.Pos,ConfiguredAreaOfEffect,candidates);
            foreach(UnitLegacy unit in candidates)
            {
                float distance=Vec2.Dist(unit.Pos,target.Pos);
                if(distance>ConfiguredAreaOfEffect||!CheckTarget(unit,unit.Pos))continue;
                int index=0;
                for(;index<results.Count;index++)
                {
                    UnitLegacy other=results[index];
                    if(unit==target&&other!=target)break;
                    if(other==target&&unit!=target)continue;
                    float otherDistance=Vec2.Dist(other.Pos,target.Pos);
                    if(distance<otherDistance||distance==otherDistance&&unit.SimulationId<other.SimulationId)break;
                }
                if(index>=MaxLinkedUnits)continue;
                results.Insert(index,unit);
                if(results.Count>MaxLinkedUnits)results.RemoveAt(results.Count-1);
            }
        }
        finally {world.ReturnUnitList(candidates);}
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||!CheckTarget(target,point))return;
        World world=Owner.World;
        var recipients=world.RentUnitList();
        try
        {
            CollectRecipients(target,recipients);
            foreach(UnitLegacy unit in recipients)
            {
                SpellLightningVisuals.CreateBeam(world,Owner,unit,LightningEffects);
                if(unit!=target)
                    foreach(string art in TargetArts)
                        foreach(string attachment in TargetAttachments)
                            world.AddSpecialEffectTarget(art,unit,attachment,lifeSpan:1f);
                RuntimeSpiritLinkBuff existing=null;
                foreach(Ability ability in unit.Abilities)
                    if(ability is RuntimeSpiritLinkBuff match&&match.Rawcode==LinkBuffRawcode)
                    {existing=match;break;}
                float duration=unit.UsesHeroSpellRules?HeroLinkDuration:LinkDuration;
                if(existing!=null)
                {existing.Refresh(this,TransferredDamageFraction,duration);continue;}
                var buff=new RuntimeSpiritLinkBuff(this,TransferredDamageFraction);
                if(!string.IsNullOrWhiteSpace(LinkBuffRawcode))
                {
                    var data=objects?.GetBuff(LinkBuffRawcode);
                    if(data!=null)buff.BindBuffObjectData(LinkBuffRawcode,data,
                        Math.Max(1,Level),Owner,this);
                    else buff.BindObjectData(LinkBuffRawcode,ObjectData,Math.Max(1,Level));
                }
                buff.Caster=Owner;
                buff.SourceAbility=this;
                buff.Owner=unit;
                buff.ApplyDuration(LinkDuration,HeroLinkDuration);
                unit.AddAbility(buff);
            }
        }
        finally {world.ReturnUnitList(recipients);}
    }
    public int LinkedCount
    {
        get
        {
            var world=Owner?.World;if(world==null)return 0;int count=0;
            foreach(UnitLegacy unit in world.AbilityMembers(typeof(RuntimeSpiritLinkBuff),LinkBuffRawcode))
                if(unit.Alive&&!unit.Removed&&world.AreAllied(Owner,unit)
                    &&RuntimeSpiritLinkBuff.IsMember(unit,LinkBuffRawcode))count++;
            return count;
        }
    }
}

/// <summary>Native 4e31f0/4ed2e0: transfer damage to allied Bspl holders without recursion.</summary>


public sealed class RuntimeSpiritLinkBuff : Buff
{
    public RuntimeSpiritLinkBuff(RuntimeSpiritLinkAbility ownerAbility,float transferredFraction)
    {
        _transferredFraction=transferredFraction;
        MembershipFamily=typeof(RuntimeSpiritLinkBuff);
    }
    public override int IncomingDamagePriority=>2; // Bspl +f8 5080b0.
    float _transferredFraction;
    public float TransferredFraction=>_transferredFraction;
    public void Refresh(RuntimeSpiritLinkAbility source,float fraction,float duration)
    {
        _transferredFraction=fraction;
        Caster=source.Owner;SourceAbility=source;
        float remaining=Permanent?0:RemainingSeconds;
        Permanent=duration<=0;Duration=Permanent?0:Math.Max(remaining,duration);
        RefreshExpiration();
    }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Spirit Link")??"Spirit Link";

    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }

    internal static bool IsMember(UnitLegacy unit,string rawcode)
    {
        var abilities=unit.Abilities.Items;
        for(int i=0;i<abilities.Count;i++)
            if(abilities[i] is RuntimeSpiritLinkBuff buff&&buff.Rawcode==rawcode)return true;
        return false;
    }

    public override void ModifyIncomingDamage(ref DamageData damage)
    {
        if(damage.IsSpiritLinkTransfer||damage.DamageType==DamageType.Universal
            ||damage.Source==null||Owner?.World==null
            ||!Owner.World.AreEnemies(Owner,damage.Source))return;
        var world=Owner.World;var recipients=world.RentUnitList();
        try
        {
            foreach(UnitLegacy unit in world.AbilityMembers(typeof(RuntimeSpiritLinkBuff),Rawcode))
                if(unit.Alive&&!unit.Removed&&world.AreAllied(Owner,unit)&&IsMember(unit,Rawcode))recipients.Add(unit);
            world.SortUnitsBySimulationId(recipients);
            if(recipients.Count==0)return;
            float transferred=Math.Max(0,(damage.Amount+damage.BonusAmount)
                *damage.DamageMultiplier)*_transferredFraction;
            if(transferred<=0)return;
            damage.DamageMultiplier*=1-_transferredFraction;
            foreach(UnitLegacy recipient in recipients)
                recipient.TakeDamage(new DamageData {Source=damage.Source,
                    Amount=transferred/recipients.Count,AttackType=AttackType.Spells,
                    DamageType=DamageType.Universal,IsSpiritLinkTransfer=true});
        }
        finally {world.ReturnUnitList(recipients);}
    }
}

public sealed class MeldOrder : COrder
{
    public MeldOrder() { }
}

#endregion

#region 潜水/下潜 Submerge (ANsu —— ASb1/ASb2/ASb3 共用)
/// <summary>
/// 下潜(鱼人/皇家守卫/Snap Dragon 换皮): 转为 `DataA` 指定的潜行单位形态。
/// 物编实测: ASb1 DataA=nmyr(美术) DataB=1 Dur=0.67 UnitID=nmys
///           ASb2 DataA=nnrg        DataB=1 Dur=0.7  UnitID=nnrs
///           ASb3 DataA=nsnp        DataB=1 Dur=0.6  UnitID=nsbs
/// 三者 `code=ANsu`, 只有 DataA/UnitID 不同 -> 同一个实现按等级取。
/// </summary>


public sealed class RuntimeSubmergeAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float TransformDuration { get; private set; }
    public string SubmergedUnitRawcode { get; private set; }="";
    public string SubmergedArtRawcode { get; private set; }="";

    public void RefreshSubmergeData()
    {
        int level=Math.Max(1,Level);
        TransformDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        string art=RuntimeAbilityNumbers.ReadString(ObjectData,"DataA",level);
        SubmergedArtRawcode=string.IsNullOrWhiteSpace(art)||art=="-"
            ?"":art.Length>4?art[..4]:art;
        string unit=RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",level);
        SubmergedUnitRawcode=string.IsNullOrWhiteSpace(unit)||unit=="-"
            ?"":unit.Length>4?unit[..4]:unit;
    }
    public override void OnLevelUp()=>RefreshSubmergeData();
    public override void OnLevelDown()=>RefreshSubmergeData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        // 原版下潜是"单位变形成潜行形态并获得状态", 由 UnitLegacy.TypeChange 管线消费。
        // 这里挂一个限时 buff 记录形态与时长, 由 D 步骤的换装组件读取;
        // 真正的单位替换在 UnitLegacy 侧按 SubmergedUnitRawcode 执行。
        if(Owner?.World==null||SubmergedUnitRawcode.Length!=4)return;
        foreach(RuntimeSubmergeBuff old in Owner.Abilities
                    .OfType<RuntimeSubmergeBuff>().ToArray())
            Owner.RemoveAbility(old);
        var buff=new RuntimeSubmergeBuff(SubmergedUnitRawcode,
            SubmergedArtRawcode);
        buff.Caster=Owner;
        buff.SourceAbility=this;
        buff.ApplyDuration(TransformDuration,TransformDuration);
        Owner.AddAbility(buff);
    }
}

/// <summary>下潜形态 buff: 记录潜行单位 rawcode, 由单位换装管线消费。</summary>

public sealed class RuntimeSubmergeBuff(
    string submergedUnit,string submergedArt) : Buff
{
    public string SubmergedUnitRawcode=>submergedUnit;
    public string SubmergedArtRawcode=>submergedArt;
    public override bool AutoDispel=>false;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Submerge")??"Submerge";
    protected override void OnBuffAdd()
    {
        // 潜行形态不可被选中/攻击不到(原版下潜期间单位隐于水下)。
        Owner.AddState(StateModType.Invisible);
    }
    protected override void OnBuffRemove()
    {
        Owner.RemoveState(StateModType.Invisible);
    }
}
#endregion

#region 影遁 Shadow Meld (AShm)
/// <summary>
/// 影遁：DataA 为普通淡入时间，DataB 为昼夜过渡时间，DataC 为动作中断重试间隔。
/// 标准 Ashm 分别为 1.5、2.5、0.5 秒；手动姿态复用普通淡入路径。
///
/// 暗夜精灵夜间静止后影遁；影遁本身不占用自动索敌抑制，敌人进入射程时
/// 该单位会照常自动开火，并在攻击起手时立即显形（原版 4e9080 只调用
/// 64bfb0 淡入服务，不碰 1e8 攻击组件 +220 计数；只有手动伏击姿态

/// 4ed4a0 才通过 478010 占用一份计数）。
/// </summary>

public sealed class RuntimeShadowMeldAbility : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float StationarySeconds { get; private set; }
    public float DayNightTransitionSeconds { get; private set; }
    public float ActionRetrySeconds { get; private set; }
    UnitShadowMeld State()=>Owner?.EcsUnit?.GetComponent<UnitShadowMeld>();
    UnitShadowMeld Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitShadowMeld>()??u.AddComponent<UnitShadowMeld>();}return s;}
    bool Melded{get=>State()?.Melded??false;set{var s=Ensure();if(s!=null)s.Melded=value;}}
    Vec2 LastPosition{get=>State()?.LastPosition??default;set{var s=Ensure();if(s!=null)s.LastPosition=value;}}
    bool? WasDay{get=>State()?.WasDay;set{var s=Ensure();if(s!=null)s.WasDay=value;}}
    bool WasBusy{get=>State()?.WasBusy??false;set{var s=Ensure();if(s!=null)s.WasBusy=value;}}
    float RetryDue{get=>State()?.RetryDue??0;set{var s=Ensure();if(s!=null)s.RetryDue=value;}}
    float FadeDue{get=>State()?.FadeDue??float.PositiveInfinity;set{var s=Ensure();if(s!=null)s.FadeDue=value;}}
    bool ManualSuppressed{get=>State()?.ManualSuppressed??false;set{var s=Ensure();if(s!=null)s.ManualSuppressed=value;}}

    public void RefreshShadowMeldData()
    {
        int level=Math.Max(1,Level);
        // Ashm uses CAbilityShadowMeld. Ahid has its own physical ambush
        // handler (RuntimeHideAbility); its object fields must not supply an
        // independent night-fade effect. Native 4f9f60 caches DataA/B/C;
        // 4e9080 uses DataA normally and DataB for a night transition;
        // 4eba40 rearms the action-interruption timer with DataC.
        StationarySeconds=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        DayNightTransitionSeconds=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        ActionRetrySeconds=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
    }
    public override void OnAdd()
    {
        RefreshShadowMeldData();
        LastPosition=Owner.Pos;
    }
    public override void OnLevelUp()=>RefreshShadowMeldData();
    public override void OnLevelDown()=>RefreshShadowMeldData();
    // 5008e0/4e4d50 register physical ambush (852131). Its stance
    // publishes idle state; the ordinary DataA fade still owns invisibility.
    public override bool IsPassive=>false;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>target==null&&Level>0
        &&Owner?.Alive==true&&!Owner.Removed&&!Owner.Stunned&&!IsDisabled&&!IsRuntimeLocked
        &&Owner.World?.IsDay==false;
    public override int ResolveCastOrderId(int requested)=>requested!=0?requested:852131;
    public override bool CheckCastOrder(int orderId)=>orderId is 0 or 852131;
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int orderId)=>new MeldOrder();
    MeldOrder ManualOrder{get=>State()?.ManualOrder;set{var s=Ensure();if(s!=null)s.ManualOrder=value;}}
    internal void EndManual()
    {
        if(ManualOrder!=null)ManualOrder=null;

        if(ManualSuppressed){Owner.RemoveState(StateModType.DisableAutoAttack);ManualSuppressed=false;}
        InterruptFade();
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        UnitLegacy owner=Owner;
        if(owner?.World==null)return;
        bool positionChanged=owner.Pos.X!=LastPosition.X||owner.Pos.Y!=LastPosition.Y;
        LastPosition=owner.Pos;
        if(!owner.Alive||Level<=0)
        {
            EndManual();
            return;
        }
        var state=State();
        if(state!=null&&state.ManualReturned){state.ManualReturned=false;RetryDue=owner.World.Now+ActionRetrySeconds;}
        float now=owner.World.Now;
        bool day=owner.World.IsDay;
        bool dayChanged=WasDay.HasValue&&WasDay.Value!=day;
        WasDay=day;
        // 移动中显形(原版: 移动立刻破隐)。
        // All active work/approach orders can move, including attack-move,
        // smart follow and cast approach. Also catch relocation without an order.
        // Hold retains its outer order while the attack ability owns combat;
        // a stationary shooter must not restart its fade between swings.
        bool manualDispatch=owner.Current is CastOrder cast&&ReferenceEquals(cast.Ability,this);
        bool busy=positionChanged
            ||owner.Attack?.EngagedTarget!=null
            ||!manualDispatch&&owner.Current!=ManualOrder&&owner.Current is not (null or COrder { Field24: 851972 } or COrder { Field24: 851993 });
        // Mirror state-change interruption, not a new DataC delay every frame
        // of a long move. An idle transition respects the remaining retry time.
        if(busy&&!WasBusy)InterruptFade();
        WasBusy=busy;
        if(day)
        {
            Unmeld();
            return;
        }
        if(busy)return;
        if(Melded)return;
        // 4e9080 refuses to start a new fade while +3c is positive or
        // +268 rejects availability. Keep ticking for day/action cleanup.
        if(IsDisabled||IsRuntimeLocked){FadeDue=float.PositiveInfinity;return;}
        if(now<RetryDue)return;
        // 4ff960 selects DataB only on the night-change notification itself.
        // A later idle/availability notification starts the normal DataA fade.
        if(dayChanged||float.IsPositiveInfinity(FadeDue))
            FadeDue=now+(dayChanged?DayNightTransitionSeconds:StationarySeconds);
        if(now+0.00001f<FadeDue)return;
        Melded=true;
        owner.AddState(StateModType.Invisible);
    }
    public override void OnOwnerActionStarted()
    {
        InterruptFade();
    }
    void InterruptFade()
    {
        Unmeld();
        RetryDue=(Owner?.World?.Now??0)+ActionRetrySeconds;
    }
    void Unmeld()
    {
        if(Melded)
        {
            Owner?.RemoveState(StateModType.Invisible);
        }
        Melded=false;
        FadeDue=float.PositiveInfinity;
    }
    public override void OnDeath()=>EndManual();
    public override void OnRemove()=>EndManual();
}
#endregion

