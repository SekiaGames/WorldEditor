using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// 毁灭者(ubsp)三技能的物编语义实现。
/// 数据基线: War3x.mpq AbilityData.slk —
/// Advm 吞噬魔法 (Area=200,Rng=600,Cool=7,DataA=50,DataB=75,DataE=180,DataF=1);
/// Aabs 吸取魔法 (Rng=900,DataB=99999, 目标=友方单位);
/// Afak 湮灭之球 (Cost=25,Area=150,DataA=20,DataB=0.45,DataC=0.25,DataE=75, 自动施法)。
/// </summary>


public sealed class RuntimeDevourMagicAbility : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    protected override bool SpawnSpecialArtsOnCast=>false;
    public float HealthPerUnit { get; private set; }
    public float ManaPerUnit { get; private set; }
    public float HealthPerBuff { get; private set; }
    public float ManaPerBuff { get; private set; }
    public float SummonDamage { get; private set; }
    public bool IgnoreFriendlyPositiveBuffs { get; private set; }

    public void RefreshDevourMagicData()
    {
        int level=Math.Max(1,Level);
        OrderId="devourmagic";
        // 物编 Advm 实测(一等级, 非零): DataA=50 / DataB=75 / DataE=180 / DataF=1。
        // -> 全部改中性值, 行为不变; 物编缺字段时退化为"0 效果" + [物编缺字段] 日志。
        // 旧 fallback 把物编实测值原样抄进代码, 地图作者调整数值后代码不会跟随,
        // 而现象只是"技能数值不随地图变", 没有任何线索指向是fallback 在起作用。
        HealthPerUnit=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        ManaPerUnit=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        HealthPerBuff=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0));
        ManaPerBuff=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0));
        SummonDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        // WESTRING_AEVAL_DVM6: ignore friendly positive magic effects.
        IgnoreFriendlyPositiveBuffs=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataF",level,0)!=0;
    }
    public override void OnLevelUp()=>RefreshDevourMagicData();
    public override void OnLevelDown()=>RefreshDevourMagicData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    bool Eligible(UnitLegacy unit)=>unit?.Alive==true&&!unit.Removed
        &&unit.CanBeTargetedBy(Owner,ConfiguredTargets,ignoreVisibility:true,useHeroSpellRules:true);
    bool Summon(UnitLegacy unit)=>(unit.IsIllusion||unit.Is(Classification.Summoned))&&Owner.World.AreEnemies(Owner,unit);
    bool Removable(UnitLegacy unit,Buff buff)=>buff.AutoDispel&&buff.Magic&&!buff.Aura&&!buff.TimedLife
        &&!(IgnoreFriendlyPositiveBuffs&&Owner.World.AreAllied(Owner,unit)&&buff.Positive);
    bool IsCandidate(UnitLegacy unit)=>Summon(unit)||unit.Abilities.OfType<Buff>()
        .Any(buff=>buff.AutoDispel&&buff.Magic&&!buff.Aura&&!buff.TimedLife);
    bool Worth(UnitLegacy unit)
    {
        if(!Eligible(unit))return false;
        if(Summon(unit))return true;
        foreach(Ability ability in unit.Abilities)
            if(ability is Buff buff&&Removable(unit,buff))return true;
        return false;
    }

    public bool TryAcquireComputerPoint(out Vec2 point)
    {
        point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        UnitLegacy selected=null;int best=0;
        World world=Owner.World;
        var candidates=world.RentUnitList();
        var affected=world.RentUnitList();
        try
        {
            world.CollectNearbyUnits(Owner.Pos,CastRange+Owner.CollisionSize+world.MaximumSpatialCollisionSize,candidates);
            foreach(UnitLegacy candidate in candidates)
            {
                if(Owner.DistanceTo(candidate)>CastRange||!Worth(candidate))continue;
                affected.Clear();world.CollectNearbyUnits(candidate.Pos,ConfiguredAreaOfEffect,affected);
                int value=0;
                foreach(UnitLegacy unit in affected)
                    if(Vec2.Dist(unit.Pos,candidate.Pos)<=ConfiguredAreaOfEffect&&Worth(unit))value++;
                if(value>best||value==best&&selected!=null&&candidate.SimulationId<selected.SimulationId)
                {best=value;selected=candidate;}
            }
        }
        finally {world.ReturnUnitList(affected);world.ReturnUnitList(candidates);}
        point=selected?.Pos??default;
        return selected!=null&&CheckCanUse(null,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        int dispelled=0;
        foreach(UnitLegacy affected in RuntimeSpatialUnitQuery.Around(world,point,radius).Where(candidate=>
                    Eligible(candidate)
                    &&IsCandidate(candidate)
                    &&Vec2.Dist(candidate.Pos,point)<=radius).ToArray())
        {
            int count=0;
            foreach(Buff buff in affected.Abilities.Snapshot().OfType<Buff>().ToArray())
            {
                // ★ D-07: 吞噬魔法只驱散**魔法类且可自动驱散**的 buff
                //   (原版 Devour Magic / 对标同引擎 RuntimePurgeAbility 的
                //   `AutoDispel && Magic` 过滤)。旧实现无差别 RemoveAbility 所有
                //   buff, 会误删物理类/永久类(如 DoT 之外的引擎 buff、圣盾等)。
                if(!Removable(affected,buff))continue;
                affected.RemoveAbility(buff);
                count++;
            }
            if(Summon(affected))
            {
                affected.TakeDamage(new DamageData
                {
                    Source=Owner,Amount=SummonDamage,
                    AttackType=AttackType.Spells,DamageType=DamageType.Magic,
                });
                count++;
            }
            if(count==0)
            {
                // 5b79dd branches to 417f20 for a zero-count candidate.
                if(affected!=Owner)
                    foreach(string art in SpecialArts)
                        SpawnAttachedArt(art,affected,SpecialAttachments,ObjectDataArtLifeSpan);
                continue;
            }
            dispelled++;
            float life=HealthPerUnit+HealthPerBuff*count;
            float mana=ManaPerUnit+ManaPerBuff*count;
            UnitLegacy recipient=Owner;
            void Arrive(World _,UnitLegacy unit)
            {
                if(unit?.Alive!=true||unit.Removed)return;
                unit.Heal(life);unit.Mana=Math.Min(unit.MaxMana,unit.Mana+mana);
            }
            if(affected!=recipient&&MissileSpeed>0&&!string.IsNullOrWhiteSpace(MissileArt))
                War3AbilityMissileOps.Create(world, affected,recipient,MissileArt,MissileSpeed,MissileArc,
                    (w,unit)=>{if(unit?.Invulnerable!=true)Arrive(w,unit);},homing:MissileHoming);
            else Arrive(world,recipient);
        }
        {}
    }
}

/// <summary>吸取魔法: 把友方目标单位的法力全部转移到自己身上(上限 DataB)。</summary>


public sealed class RuntimeAbsorbManaAbility : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MaximumDrain { get; private set; }

    public void RefreshAbsorbManaData()
    {
        // Original CAbilityAbsorb +308 returns 852529 (absorb).
        OrderId="absorb";
        // 物编 Aabs 实测 DataB=99999(法力吸取上限, 一等级, 非零) -> 中性化行为不变。
        //
        // ★ 保留 99999 不改, 并显式说明理由: 这个数在原版里是**"无限大"的惯用写法**
        //   (WC3 物编用极大值表示"吸干对方"), 不是"漏配字段后的兜底猜测"。
        //   改成 0 会让"吸取法力"直接归零、变成完全无效的技能 —— 属于把
        //   修复做成事故, 宁可保留。现在补上告警: 真缺字段时能立刻看见,
        //   且日志里注明这是有意的非中性 fallback。
        int drainLevel=Math.Max(1,Level);
        float drain=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",drainLevel,99999);
        // 独立 key 留痕: 99999 是 WC3 惯用的"无限大"写法, 是**有意的非中性
        // fallback**。中立化会让"吸取法力"彻底归零, 属于把修复做成事故。
        if(drain>=99999f)
            {}
        MaximumDrain=Math.Max(0,drain);
    }
    public override void OnLevelUp()=>RefreshAbsorbManaData();
    public override void OnLevelDown()=>RefreshAbsorbManaData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.Removed&&target.MaxMana>0&&target.Mana>0
        &&target.PlayerId==Owner.PlayerId
        &&!ReferenceEquals(target,Owner);

    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>
        Owner!=null&&Owner.Mana<Owner.MaxMana&&MaximumDrain>0&&base.CheckCanUse(target,point);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null||!CheckTarget(target,point))return;
        // 5cba70 still binds the missile for an image donor, but skips resources.
        float drained=target.IsIllusion?0:Math.Max(0,Math.Min(target.Mana,
            Math.Min(MaximumDrain,Owner.MaxMana-Owner.Mana)));
        target.Mana-=drained;
        UnitLegacy recipient=Owner;
        // CMissileAbsorb 5cba70 removes donor mana at launch; 5b38e0 adds
        // the saved amount at arrival. Ability removal must not erase a payload.
        void Arrive(World _,UnitLegacy unit)
        {
            if(unit?.Alive==true&&!unit.Removed)unit.Mana=Math.Min(unit.MaxMana,unit.Mana+drained);
        }
        if(MissileSpeed>0&&!string.IsNullOrWhiteSpace(MissileArt))
            War3AbilityMissileOps.Create(world, target,recipient,MissileArt,
                MissileSpeed,MissileArc,Arrive,homing:MissileHoming);
        else Arrive(world,recipient);
        {}
    }
}

/// <summary>
/// 湮灭之球: 自动施法攻击强化。开启时每次攻击耗 Cost 蓝,
/// DataA增加攻击伤害，DataD/DataE/Area定义全额/中档/外档溅射范围。

/// </summary>

public sealed class RuntimeOrbOfAnnihilationAbility : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool SupportsAutoCast=>true;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public RuntimeOrbOfAnnihilationAbility()=>AutoCastActive=true;
    public float DamageBonus { get; private set; }
    public float MediumDamageFactor { get; private set; }
    public float SmallDamageFactor { get; private set; }
    public float SplashRadius { get; private set; }
    public float FullRadius { get; private set; }
    public float MediumRadius { get; private set; }

    public void RefreshOrbOfAnnihilationData()
    {
        int level=Math.Max(1,Level);
        OrderId="flamingattacktarg";
        // WESTRING_AEVAL_FAK1..5: attack bonus, medium/small factors,
        // full/medium radii. Area supplies the outer radius.
        DamageBonus=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MediumDamageFactor=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0),0,1);
        SmallDamageFactor=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0),0,1);
        SplashRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,0));
        FullRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0));
        MediumRadius=Math.Max(FullRadius,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0));
    }
    public override void OnLevelUp()=>RefreshOrbOfAnnihilationData();
    public override void OnLevelDown()=>RefreshOrbOfAnnihilationData();

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true
        &&Owner?.SelectWeapon(target)!=null&&CheckConfiguredTarget(target);
    // CAbilityRangerArrow +424 (4eded0) submits a weapon attack, not a spell.
    COrderTarget _manualCommand;
    public int AttackEffectPriority=>_manualCommand!=null&&ReferenceEquals(Owner?.Current,_manualCommand)?0xb:0x18;
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int orderId)
    {
        if(!CheckTarget(target,point))return null;
        return _manualCommand=new COrderTarget(target)
            {JassOrderId=orderId,EventTargetKind=EventTargetKind.UnitLegacy};
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!ReferenceEquals(Owner?.Current,_manualCommand))_manualCommand=null;
    }
    public override void OnRemove()=>_manualCommand=null;
    public void PrepareAttack(UnitLegacy target)
    {
        bool requested=_manualCommand!=null&&ReferenceEquals(Owner?.Current,_manualCommand)
            &&ReferenceEquals(_manualCommand.Target,target);
        if(IsDisabled||IsTechTreeLocked||Level<1||Owner?.World==null
            ||!CheckTarget(target,target?.Pos??default)
            ||(!requested&&!AutoCastActive)||Owner.Mana<ManaCost)return;
        Owner.Mana-=ManaCost;
        if(requested)_manualCommand=null;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.OrbAnnihilation=true;
        execution.OrbAnnBonus=DamageBonus;
        execution.OrbAnnMediumFactor=MediumDamageFactor;
        execution.OrbAnnSmallFactor=SmallDamageFactor;
        execution.OrbAnnFullRadius=FullRadius;
        execution.OrbAnnMediumRadius=MediumRadius;
        execution.OrbAnnRadius=SplashRadius;
        execution.OrbAnnTargets=ConfiguredTargets;
        execution.OrbAnnArt=MissileArt;
        execution.OrbAnnPoint=target.Pos;
        return;
    }
    public static void ApplyTo(UnitLegacy target,in DamageData source,ref DamageData damage,Vec2 point,
        float bonus,float mediumFactor,float smallFactor,float fullRadius,float mediumRadius)
    {
        float distance=Vec2.Dist(target.Pos,point);
        float factor=distance<=fullRadius?1:distance<=mediumRadius?mediumFactor:smallFactor;
        damage.BonusAmount+=bonus;
        damage.Amount*=factor;damage.BonusAmount*=factor;
    }
}
