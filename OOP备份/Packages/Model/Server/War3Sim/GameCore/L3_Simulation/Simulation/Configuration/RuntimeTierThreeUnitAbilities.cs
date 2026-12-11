using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Freezing Breath（Afrz）：攻击建筑后使其在 Dur 内停止攻击与生产。</summary>


public sealed class RuntimeFreezingBreathAbility(War3ObjectData objects) : Ability
{
    public int AttackEffectPriority=>0x18; // 586fe0 / 586d70.
    TargetFlags CastTargets;
    public override bool IsPassive=>true;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float Duration { get; private set; }
    public float Radius { get; private set; }
    public string BuffRawcode { get; private set; }="";

    public void RefreshFreezingBreathData()
    {
        int level=Math.Max(1,Level);
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Area",level,0));
        BuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level));
        CastTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        CastTargets|=TargetFlags.Structure|TargetFlags.Enemy|TargetFlags.Alive
            |TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshFreezingBreathData();
    public override void OnLevelDown()=>RefreshFreezingBreathData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void PrepareAttack(UnitLegacy target)
    {
        // 586d70 checks target admission before reserving the primary effect.
        // A building-only breath cannot suppress the ordinary frost attack
        // when this missile is aimed at a unit.
        if(IsDisabled||IsTechTreeLocked||Owner==null||target?.Alive!=true
            ||!target.IsBuilding||!target.CanBeTargetedBy(Owner,CastTargets,useHeroSpellRules:true))return;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.FreezingBreath=true;
        execution.FreezingCenter=target.Pos;
        execution.FreezingDuration=Duration;
        execution.FreezingRadius=Radius;
        execution.FreezingTargets=CastTargets;
        execution.FreezingRawcode=BuffRawcode;
        execution.FreezingBuffData=objects?.GetBuff(BuffRawcode);
        execution.FreezingAbilityData=ObjectData;
        execution.FreezingLevel=Math.Max(1,Level);
        return;
    }

    public void ApplyFreezingHit(UnitLegacy source,UnitLegacy target,in DamageData damage,Vec2 center,
        float duration,float radius,TargetFlags targets,string rawcode,ET.OpenWC3.Game.BuffTypeData buffData,
        ET.OpenWC3.IRuntimeObjectData abilityData,int level,Ability ability)
    {
        if(target?.Alive!=true||target.Removed||!target.IsBuilding
            ||!target.CanBeTargetedBy(source,targets,useHeroSpellRules:true))return;
        if(damage.IsSecondaryAttack&&!WithinArea(source,target,center,radius))return;
        foreach(RuntimeFreezingBreathBuff old in target.Abilities
                .OfType<RuntimeFreezingBreathBuff>().ToArray())
            target.RemoveAbility(old);
        var buff=new RuntimeFreezingBreathBuff { Duration=duration };
        if(buffData!=null)buff.BindBuffObjectData(rawcode,buffData,level,source,ability);
        else buff.BindObjectData(rawcode,abilityData,level);
        buff.Duration=duration;
        target.AddAbility(buff);
    }
    static bool WithinArea(UnitLegacy source,UnitLegacy target,Vec2 center,float radius)
    {
        float effective=ET.StandalonePathing.Core.NativeSoftFloat.Add(radius/32f,
            Math.Max(0,target.CollisionSize)/32f);
        float originX=source.World?.Terrain?.OriginX??0;
        float originY=source.World?.Terrain?.OriginY??0;
        float dx=ET.StandalonePathing.Core.NativeSoftFloat.Add(Cell(target.Pos.X,originX),-Cell(center.X,originX));
        float dy=ET.StandalonePathing.Core.NativeSoftFloat.Add(Cell(target.Pos.Y,originY),-Cell(center.Y,originY));
        float square=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(effective,effective);
        float distance=ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dx,dx),
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dy,dy));
        return square>distance||Math.Abs(ET.StandalonePathing.Core.NativeSoftFloat.Add(distance,-square))<.001f;
    }
    static float Cell(float value,float origin)=>ET.StandalonePathing.Core.NativeSoftFloat.Add(value,-origin)/32f;
    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}



public sealed class RuntimeFreezingBreathBuff : Buff
{
    public RuntimeFreezingBreathBuff() { PausesConstruction = true; _positive=false; }

    public override string Name=>ObjectData?.GetString("Bufftip","Freezing Breath")
        ??"Freezing Breath";
    protected override void OnBuffAdd()
    {
        Owner.AddState(StateModType.Disarm);
        Owner.AddState(StateModType.DisableAutoCast);
    }
    protected override void OnBuffRemove()
    {
        Owner.RemoveState(StateModType.Disarm);
        Owner.RemoveState(StateModType.DisableAutoCast);
    }
}

/// <summary>Pulverize（Awar）：普攻按 DataA 概率造成全额/半额两圈范围伤害。</summary>


public sealed class RuntimePulverizeAbility : Ability
{
    // Original 5e3210 table; its rounded five-percent buckets differ from
    // recomputing a modern PRD coefficient (stock 25% uses .0819).
    [StaticField]
    static readonly float[] ProcCoefficients=new uint[]
    {
        0x00000000u,0x3b79096cu,0x3c70d845u,0x3d03126fu,0x3d600d1cu,0x3da7bb30u,0x3de69ad4u,
        0x3e159b3du,0x3e39db23u,0x3e5fa440u,0x3e832ca5u,0x3e973190u,0x3eaaa64cu,0x3ec19653u,
        0x3ed73190u,0x3eebe0dfu,0x3f000000u,0x3f147454u,0x3f2aa64cu,0x3f45460bu,0x3f800000u,
    }.Select(BitConverter.UInt32BitsToSingle).ToArray();
    TargetFlags CastTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float Chance { get; private set; }
    public float ProcBaseChance { get; private set; }
    public int ProcAttempts=>ProcState()?.Attempts??1;
    UnitPulverizeProc ProcState()
    {
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        return unit?.GetComponent<UnitPulverizeProc>() ?? unit?.AddComponent<UnitPulverizeProc>();
    }
    public float Damage { get; private set; }
    public float FullRadius { get; private set; }
    public float HalfRadius { get; private set; }

    public void RefreshPulverizeData()
    {
        int level=Math.Max(1,Level);
        float percent=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        Chance=Math.Clamp(percent/100f,0,1);
        ProcBaseChance=ProcCoefficients[Math.Clamp((int)(percent*.2f+.5f),0,20)];
        Damage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        FullRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0));
        HalfRadius=Math.Max(FullRadius,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,FullRadius));
        CastTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        CastTargets|=TargetFlags.Alive;
    }
    public override void OnLevelUp()=>RefreshPulverizeData();
    public override void OnLevelDown()=>RefreshPulverizeData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void TryLaunchPulverize(UnitLegacy target)
    {
        if(IsDisabled||Owner?.World==null||target?.Alive!=true)return;
        // 5866d0 resets the failure counter only on a proc; 562e80 releases
        // the area effect independently of the ordinary attack's final damage.
        UnitPulverizeProc proc=ProcState();
        if(proc==null)return;
        if(Owner.World.Rng.NextSingle()>ProcBaseChance*proc.Attempts)
        {proc.Attempts++;return;}
        proc.Attempts=1;
        if(Owner.IsIllusion)return; // 592d80 rejects the illusion source.
        Vec2 center=Owner.Pos;
        foreach(UnitLegacy victim in RuntimeSpatialUnitQuery.Around(Owner.World,center,HalfRadius).Where(unit=>unit.Alive&&!unit.Removed
                    &&!ReferenceEquals(unit,Owner)&&CanAffect(unit)
                    &&Vec2.Dist(unit.Pos,center)<=HalfRadius)
                .OrderBy(unit=>unit.SimulationId).ToArray())
        {
            float amount=Vec2.Dist(victim.Pos,center)<=FullRadius?Damage:Damage*.5f;
            victim.TakeDamage(new DamageData { Source=Owner,Amount=amount,
                AttackType=AttackType.Spells,DamageType=DamageType.Enhanced });
        }
        foreach(string art in SpecialArts)
            Owner.World.AddSpecialEffect(art,center,lifeSpan:1.2f);
        // ★ 原版 Awar 在**任何一层** AbilityData.slk(war3/War3x/War3Patch) 与
        //   OrcAbilityFunc.txt 里都没有 art 列 —— 只配了图标 PASBTNSmash.blp；
        //   CAbilityWarStomp(0x6fa0519c) 也仅覆写 +308(UI 记录)、+348(数据指针)、
        //   +358(命令回调)，范围释放函数 0x6f562e80 在派发完两圈伤害后只调
        //   0x6f40a0a0(施法者) 播一次"攻击重击"通知(0x6f33b190/0x6f32da10 声音链)。
        //   换句话说：原版粉碎本身没有内置模型，表现完全由物编 art 列驱动。
        //   这里把其余三类 art 一并接入，自定义地图给"粉碎"配了艺术列时就能看到；
        //   原版数据下这些列表为空，不会凭空生成模型(不引入非原版特效)。
        foreach(string art in AreaEffectArts)
            Owner.World.AddSpecialEffect(art,center,lifeSpan:1.2f);
        foreach(string art in EffectArts)
            Owner.World.AddSpecialEffect(art,center,lifeSpan:1.2f);
        foreach(string art in CasterArts)
            SpawnAttachedArt(art,Owner,CasterAttachments,1.2f);
    }
    bool CanAffect(UnitLegacy target)
    {
        // A player-issued attack can ignore factions for its primary target;
        // that order flag must not broaden the passive area effect's targets.
        var relations=CastTargets&(TargetFlags.Enemy|TargetFlags.Ally);
        bool allied=Owner.World.AreAllied(Owner,target);
        if((relations==TargetFlags.Enemy&&allied)||(relations==TargetFlags.Ally&&!allied))return false;
        return target.CanBeTargetedBy(Owner,CastTargets,ignoreVisibility:true,useHeroSpellRules:true);
    }
}

/// <summary>Corrosive Breath（Acor）：攻击建筑后按 DataA 每秒造成 Dur 秒伤害。</summary>


public sealed class RuntimeCorrosiveBreathAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool IsPassive=>true;
    public float DamagePerSecond { get; private set; }
    public float Duration { get; private set; }
    public void RefreshCorrosiveBreathData()
    {
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
    }
    public override void OnLevelUp()=>RefreshCorrosiveBreathData();
    public override void OnLevelDown()=>RefreshCorrosiveBreathData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public BuffTypeData BuffData(string rawcode)=>objects?.GetBuff(rawcode);
}



public sealed class RuntimeCorrosiveBreathBuff : Buff
{
    float _damagePerSecond;
    public RuntimeCorrosiveBreathBuff(float damagePerSecond) { _damagePerSecond=damagePerSecond; _positive=false; }

    float _accumulator;
    public override string Name=>"Corrosive Breath";
    protected override void OnBuffAdd()=>_accumulator=0;
    protected override void OnBuffRemove()=>_accumulator=0;
    public override void OnTick(float dt)
    {
        _accumulator+=Math.Max(0,dt);
        while(_accumulator>=1f&&Owner.Alive)
        {
            _accumulator-=1f;
            Owner.TakeDamage(new DamageData { Source=Caster,Amount=_damagePerSecond,
                AttackType=AttackType.Spells,DamageType=DamageType.Magic });
        }
        base.OnTick(dt);
    }
}


/// <summary>Dispel/Abolish Magic: target selection and effect polarity are separate.</summary>

public sealed class RuntimeDispelMagicAbility : Ability
{
    TargetFlags CastTargets;
    bool _area;
    bool _removeBothPolarities;
    public RuntimeDispelMagicAbility(bool area)=>_area=area;
    protected override bool SpawnTargetArtsOnCast=>!_area;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>_area?AbilityTargetMode.Point:AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>!_area;
    public float SummonedDamage { get; private set; }
    public float Radius { get; private set; }
    public void RefreshDispelData()
    {
        int level=Math.Max(1,Level);
        _removeBothPolarities=string.Equals(ObjectData?.GetString("code",ObjectData.BaseId),
            "Adis",StringComparison.OrdinalIgnoreCase);
        if(string.IsNullOrWhiteSpace(OrderId)&&Rawcode.Equals("Adcn",StringComparison.Ordinal))
            OrderId="disenchant";
        SummonedDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Area",level,0));
        CastTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        // Relationship defaults and authored sets belong to the shared mask
        // classifier. Buff polarity is a separate dispel-specific predicate.
    }
    public override void OnLevelUp()=>RefreshDispelData();
    public override void OnLevelDown()=>RefreshDispelData();
    bool IsAutoDispelPrototype=>(ObjectData?.GetString("code",Rawcode)??Rawcode)
        .Equals("Aadm",StringComparison.OrdinalIgnoreCase);
    bool WorthDispelling(UnitLegacy unit)
    {
        if(unit?.Alive!=true||unit.Removed||Owner==null)return false;
        if(_removeBothPolarities&&!unit.CanBeTargetedBy(Owner,CastTargets,useHeroSpellRules:true))return false;
        bool ally=Owner.World?.AreAllied(Owner,unit)??Owner.Team==unit.Team;
        if(!ally&&(unit.IsIllusion||unit.Identity.Is(Classification.Summoned)))return true;
        foreach(Ability ability in unit.Abilities)
            if(ability is Buff buff&&buff.Magic&&buff.AutoDispel
                &&(!_removeBothPolarities||!buff.Aura&&!buff.TimedLife)
                &&(ally?!buff.Positive:buff.Positive))return true;
        return false;
    }
    // Area dispels may be needed around allies even when no enemy is nearby.
    // Keep this separate from player autocast: Disenchant has no autocast toggle.
    public bool TryAcquireComputerPoint(out Vec2 point)
    {
        point=default;
        if(!_area||Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)
            return false;
        UnitLegacy best=null;
        int bestValue=0;
        World world=Owner.World;
        var candidates=world.RentUnitList();
        var affected=world.RentUnitList();
        try
        {
            world.CollectNearbyUnits(Owner.Pos,CastRange+Owner.CollisionSize+world.MaximumSpatialCollisionSize,candidates);
            foreach(UnitLegacy candidate in candidates)
            {
                if(candidate.Removed||candidate.Hidden||Owner.DistanceTo(candidate)>CastRange
                    ||!WorthDispelling(candidate))continue;
                affected.Clear();world.CollectNearbyUnits(candidate.Pos,Radius,affected);
                int value=0;
                foreach(UnitLegacy unit in affected)
                    if(!unit.Removed&&!unit.Hidden&&Vec2.Dist(unit.Pos,candidate.Pos)<=Radius
                        &&WorthDispelling(unit))value++;
                if(value>bestValue||value==bestValue&&best!=null
                    &&(Owner.DistanceTo(candidate)<Owner.DistanceTo(best)
                        ||Owner.DistanceTo(candidate)==Owner.DistanceTo(best)
                        &&candidate.SimulationId<best.SimulationId))
                {best=candidate;bestValue=value;}
            }
        }
        finally {world.ReturnUnitList(affected);world.ReturnUnitList(candidates);}
        if(best==null)return false;
        point=best.Pos;
        return CheckCanUse(null,point);
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        _area?target==null:target?.CanBeTargetedBy(Owner,CastTargets,useHeroSpellRules:true)==true
            &&(IsAutoDispelPrototype||WorthDispelling(target));
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        if(IsAutoDispelPrototype)return TryAcquireNativeAutoDispel(out target,out point);
        return TryAcquireLegacyAutoDispel(out target,out point);
    }
    bool TryAcquireNativeAutoDispel(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        bool ai=Owner.World.ComputerSpellAi(Owner.PlayerId);
        float radius=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(Owner.DefaultAcquisitionRange,
            CastRange,ai,Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        float castRadius=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(CastRange,Owner.CollisionSize);
        float threshold=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(castRadius,castRadius);
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);float best=0;
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.InCastRange(Owner,radius))
        {
            if(!CheckCanUse(candidate,candidate.Pos)||Owner.DistanceTo(candidate)>radius
                ||!ai&&candidate.Is(Classification.Ward))continue;
            bool shared=Owner.World.SharedSpellsQuery(Owner,candidate);
            if(!candidate.Abilities.OfType<Buff>().Any(b=>b.Magic&&War3UnitBridge.CanAutoDispel(b,Owner)&&!b.Aura&&!b.TimedLife
                &&b.Positive!=shared&&(!b.DispelSourceRequiresLevel||HasDispelSourceLevel)))continue;
            Vec2 pos=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(pos.X,pos.Y));
            bool inside=distance<=threshold,bestInside=best<=threshold;
            if(target!=null&&(inside==bestInside?(inside?distance<best:distance>=best):!inside))continue;
            target=candidate;best=distance;
        }
        point=target?.Pos??default;return target!=null;
    }
    bool TryAcquireLegacyAutoDispel(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        World world=Owner.World;
        var candidates=world.RentUnitList();
        try
        {
            world.CollectNearbyUnits(Owner.Pos,CastRange+Owner.CollisionSize+world.MaximumSpatialCollisionSize,candidates);
            float bestDistance=float.PositiveInfinity;
            foreach(UnitLegacy unit in candidates)
            {
                float distance=Owner.DistanceTo(unit);
                if(distance>CastRange||!WorthDispelling(unit)||!CheckCanUse(unit,unit.Pos))continue;
                if(target!=null&&(distance>bestDistance||distance==bestDistance
                    &&unit.SimulationId>=target.SimulationId))continue;
                target=unit;bestDistance=distance;
            }
        }
        finally {world.ReturnUnitList(candidates);}
        point=target?.Pos??default;
        return target!=null&&CheckCanUse(target,point);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        IEnumerable<UnitLegacy> affected=_area
            ?RuntimeSpatialUnitQuery.Around(Owner.World,point,Radius).Where(unit=>unit.Alive&&!unit.Removed
                &&Vec2.Dist(unit.Pos,point)<=Radius
                &&(!_removeBothPolarities||unit.CanBeTargetedBy(Owner,CastTargets,ignoreVisibility:true,useHeroSpellRules:true))):new[]{target};
        foreach(UnitLegacy unit in affected.Where(unit=>unit!=null).OrderBy(unit=>unit.SimulationId).ToArray())
        {
            if(_area)foreach(string art in TargetArts)
                SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);
            bool ally=Owner.World.AreAllied(Owner,unit);
            // Aadm +424 -> 52feb0 reads DataC when this map constant is set.
            // Candidate SHARED_SPELLS and effect PASSIVE are distinct queries.
            bool both=_removeBothPolarities;
            if(IsAutoDispelPrototype)
                both=(Owner.World.GameplayConfig).AbolishMagicDispelSmart
                    ?RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",Math.Max(1,Level),0)==0
                    :!IsAutomaticCastRequest;
            foreach(Buff buff in unit.Abilities.OfType<Buff>().Where(buff=>buff.Magic
                        &&(IsAutoDispelPrototype?(!IsAutomaticCastRequest||War3UnitBridge.CanAutoDispel(buff,Owner)):buff.AutoDispel)
                        &&(!(_removeBothPolarities||IsAutoDispelPrototype)||!buff.Aura&&!buff.TimedLife)
                        &&(!IsAutoDispelPrototype||!IsAutomaticCastRequest||!buff.DispelSourceRequiresLevel||HasDispelSourceLevel)
                        &&(both||(ally?!buff.Positive:buff.Positive))).ToArray())
                unit.RemoveAbility(buff);
            if(!ally&&(unit.IsIllusion||unit.Identity.Is(Classification.Summoned))&&SummonedDamage>0)
                unit.TakeDamage(new DamageData { Source=Owner,Amount=SummonedDamage,
                    AttackType=AttackType.Spells,DamageType=DamageType.Magic });
        }
    }








}

/// <summary>Possession（Aps2）：限制目标等级，完成后牺牲女妖并永久转移目标。</summary>

public sealed class RuntimePossessionAbility : Ability
{
    TargetFlags CastTargets;
    UnitPossession State()=>Owner?.EcsUnit?.GetComponent<UnitPossession>();
    UnitPossession Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitPossession>()??u.AddComponent<UnitPossession>();}return s;}
    UnitLegacy CastTarget{get=>State()?.Target;set{var s=Ensure();if(s!=null)s.Target=value;}}
    float CastRemaining{get=>State()?.Remaining??0;set{var s=Ensure();if(s!=null)s.Remaining=value;}}
    bool AppliedInvulnerable{get=>State()?.TargetInvulnerable??false;set{var s=Ensure();if(s!=null)s.TargetInvulnerable=value;}}
    bool AppliedMagicImmune{get=>State()?.TargetMagicImmune??false;set{var s=Ensure();if(s!=null)s.TargetMagicImmune=value;}}
    bool AppliedStunned{get=>State()?.TargetStunned??false;set{var s=Ensure();if(s!=null)s.TargetStunned=value;}}
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumLevel { get; private set; }
    public float ChannelDuration { get; private set; }
    // Pos2 is Damage Amplification, not a channel rate. Original 49aec0
    // multiplies both damage amounts while the channel flag is set.
    public float DamageAmplification { get; private set; }
    public bool TargetInvulnerable { get; private set; }
    public bool TargetMagicImmune { get; private set; }
    public override float ExpectedChannelDuration=>CastRemaining>0?CastRemaining:ChannelDuration;
    public void RefreshPossessionData()
    {
        int level=Math.Max(1,Level);
        MaximumLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        DamageAmplification=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,1));
        ChannelDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        TargetInvulnerable=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,0)!=0;
        TargetMagicImmune=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataD",level,0)!=0;
        CastTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        CastTargets|=TargetFlags.Enemy|TargetFlags.NonHero|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshPossessionData();
    public override void OnLevelDown()=>RefreshPossessionData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true
        &&!target.IsHero&&target.TypeLevel<=MaximumLevel
        &&target.CanBeTargetedBy(Owner,CastTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point)||Owner?.Alive!=true)return;
        CastTarget=target;ChannelTarget=target;CastRemaining=ChannelDuration;
        if(TargetInvulnerable)
        {
            target.AddState(StateModType.Invulnerable);AppliedInvulnerable=true;
        }
        if(TargetMagicImmune)
        {
            target.AddState(StateModType.MagicImmune);AppliedMagicImmune=true;
        }
        target.AddState(StateModType.Stun);AppliedStunned=true;
        Owner.Flags|=UnitFlags.Channeling;
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        // Revalidate the relationship and the caster for the whole channel.
        // Without this, a dead banshee (or a target that changed sides while the
        // spell was in flight) could still finish possession on a later tick.
        if(Owner?.Alive!=true||Owner.Removed||Owner.Silenced||IsDisabled||!IsStillValidChannelTarget(CastTarget))
        {
            FinishChannel(interrupted:true);return;
        }
        CastRemaining-=Math.Max(0,dt);
        if(CastRemaining<=0)FinishChannel(interrupted:false);
    }
    bool IsStillValidChannelTarget(UnitLegacy target)=>target?.Alive==true&&!target.Removed
        &&!target.IsHero&&target.TypeLevel<=MaximumLevel
        &&Owner?.World!=null&&Owner.World.AreEnemies(Owner,target);
    public override void ModifyIncomingDamage(ref DamageData damage)
    {
        if(!IsChanneling||CastTarget==null)return;
        damage.Amount*=DamageAmplification;damage.BonusAmount*=DamageAmplification;
    }
    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        UnitLegacy possessed=CastTarget;
        ClearChannelProtection();
        CastTarget=null;CastRemaining=0;
        if(!successful||possessed?.Alive!=true||Owner?.Alive!=true)return;
        TransferOwnership(possessed,Owner);
        // Possession consumes the banshee as a unit lifecycle operation; it is
        // not damage and therefore must not be prevented by its channel immunity.
        Owner.Death.Die(Owner);
    }
    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        ClearChannelProtection();
        base.OnRemove();
    }
    void ClearChannelProtection()
    {
        if(AppliedInvulnerable)CastTarget?.RemoveState(StateModType.Invulnerable);
        if(AppliedMagicImmune)CastTarget?.RemoveState(StateModType.MagicImmune);
        if(AppliedStunned)CastTarget?.RemoveState(StateModType.Stun);
        AppliedInvulnerable=false;AppliedMagicImmune=false;AppliedStunned=false;
    }

    internal static void TransferOwnership(UnitLegacy target,UnitLegacy newOwner)
    {
        int previous=target.PlayerId;
        target.PlayerId=newOwner.PlayerId;target.Team=newOwner.Team;
        target.TeamColorIndex=newOwner.TeamColorIndex;target.HasCustomTeamColor=false;
        // Ownership refreshes the new player's alliances without transferring
        // the caster's unit-specific vision grants to the converted unit.
        target.ForceIssue(new COrder(851972));






        EventBus.Fire(target.World, new EventContext { Event=GameEvent.UnitChangedOwner,












            Source=target,Target=target,TriggerUnit=target,TriggerPlayerId=previous,


















            PreviousOwnerId=previous });

    }
}

/// <summary>Control Magic（Acmg）：按目标当前生命消耗魔法并夺取召唤单位。</summary>

public sealed class RuntimeControlMagicAbility : Ability
{
    War3ObjectData _objects;
    public RuntimeControlMagicAbility() { }
    public RuntimeControlMagicAbility(War3ObjectData objects) { _objects=objects; }
    TargetFlags CastTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumLevel { get; private set; }
    public float ManaPerHitPoint { get; private set; }
    public bool UsesCurrentLife { get; private set; }
    public void RefreshControlMagicData()
    {
        int level=Math.Max(1,Level);
        MaximumLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        ManaPerHitPoint=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        UsesCurrentLife=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,1)!=0;
        CastTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        CastTargets|=TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    float DynamicCost(UnitLegacy target)=>Math.Max(0,target==null?0:
        UsesCurrentLife?target.Life:target.MaxLife)*ManaPerHitPoint;
    public override void OnLevelUp()=>RefreshControlMagicData();
    public override void OnLevelDown()=>RefreshControlMagicData();
    bool IsLegalTarget(UnitLegacy target)=>Owner!=null&&target?.Alive==true&&!target.Removed
        &&!target.MagicImmune
        &&target.Identity.Is(Classification.Summoned)&&target.TypeLevel<=MaximumLevel
        &&target.CanBeTargetedBy(Owner,CastTargets,useHeroSpellRules:true);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>IsLegalTarget(target)
        &&Owner.Mana>=ManaCost+DynamicCost(target);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>CheckTarget(target,point);
    public bool ChargeControlMagicCost()
    {
        // Recompute the complete native cost at the effect boundary. Charging
        // only the base cost allows a windup mana drain to steal for free.
        if(!IsLegalTarget(CastTarget))return false;
        float cost=ManaCost+DynamicCost(CastTarget);
        if(Owner.Mana<cost)return false;
        Owner.Mana-=cost;
        return true;
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!IsLegalTarget(target))return;
        // Native 4AC8E0 retains an existing running non-magic lifetime.
        // A stopped lifetime is removed before ownership changes, then Bcmg
        // is attached using Control Magic's duration (zero means permanent).
        var previous=target.Abilities.OfType<RuntimeTimedLifeAbility>().FirstOrDefault();
        // UnitApplyTimedLife can carry a raw buff ID absent from object data;
        // that fallback still owns a running timer on the unit fields.
        bool retain=previous!=null?!previous.Permanent:
            !string.IsNullOrEmpty(target.TimedLifeBuffRawcode)&&target.TimedLifeRemaining>=0;
        if(previous!=null&&!retain)target.Abilities.Remove(previous);
        else if(!retain)
        {
            target.TimedLifeBuffRawcode="";target.TimedLifeRemaining=-1;
        }
        RuntimePossessionAbility.TransferOwnership(target,Owner);
        if(retain)return;
        int level=Math.Max(1,Level);
        string buff=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level,"Bcmg");
        if(string.IsNullOrWhiteSpace(buff)||buff=="-")buff="Bcmg";
        float duration=RuntimeAbilityNumbers.ReadFloat(ObjectData,target.UsesHeroSpellRules?"HeroDur":"Dur",level,0);

        RuntimeAbilityFactory.ApplyTimedLife(_objects,target,buff.Trim(),duration,permanent:duration<=0);
    }
}

/// <summary>Spell Steal（Asps）：敌方正面 Buff 转给友军，友方负面 Buff 转给敌军。</summary>

public sealed class RuntimeSpellStealAbility : Ability
{
    TargetFlags CastTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public void RefreshSpellStealData()
    {
        int level=Math.Max(1,Level);
        CastTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        CastTargets|=TargetFlags.Alive;
    }
    public override void OnLevelUp()=>RefreshSpellStealData();
    public override void OnLevelDown()=>RefreshSpellStealData();
    // Auto-cast admission runs this for every candidate in range on every AI scan,
    // so it walks the attachment list directly instead of building an OfType/Where
    // iterator pair per candidate. Predicate and attachment order are unchanged.
    bool TrySelectStealableBuff(UnitLegacy target,out Buff selected)
    {
        selected=null;
        if(target?.Alive!=true||Owner==null)return false;
        bool ally=Owner.World.AreAllied(Owner,target);
        int level=0,priority=0;float fraction=0;
        foreach(Ability candidate in target.Abilities)
        {
            if(candidate is not Buff buff||!buff.Magic||!buff.AutoDispel
                ||!buff.SpellStealable)continue;
            // Native 470570/46fc90 allow negative Hex under either directional
            // PASSIVE or SHARED_SPELLS; the reverse relation does not qualify it.
            if(buff is RuntimeHexBuff
                ?!ally&&!Owner.World.SharedSpellsQuery(Owner,target)
                :ally==buff.Positive)continue;
            float remaining=buff.SpellStealRemainingFraction;
            if(!ET.StandalonePathing.Combat.NativeSpellStealBuffSelection.ShouldReplace(
                buff.SpellStealLevelIndex,buff.SpellStealSourcePriority,remaining,level,priority,fraction))continue;
            selected=buff;level=buff.SpellStealLevelIndex;priority=buff.SpellStealSourcePriority;fraction=remaining;
        }
        return selected!=null;
    }
    Buff Stealable(UnitLegacy target)=>TrySelectStealableBuff(target,out Buff buff)?buff:null;
    public Buff SelectStealableBuff(UnitLegacy target)
    {
        TrySelectStealableBuff(target,out Buff selected);
        return selected;
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.CanBeTargetedBy(Owner,CastTargets,useHeroSpellRules:true)==true&&Stealable(target)!=null;
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null)return false;
        bool ai=Owner.World.ComputerSpellAi(Owner.PlayerId);
        float radius=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(Owner.DefaultAcquisitionRange,
            CastRange,ai,Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        float castRadius=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(CastRange,Owner.CollisionSize);
        float threshold=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(castRadius,castRadius);
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);
        float best=0;Buff selectedBuff=null;
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.InCastRange(Owner,radius))
        {
            if(Owner.DistanceTo(candidate)>radius||!CheckCanUse(candidate,candidate.Pos))continue;
            Buff buff=SelectStealableBuff(candidate);
            if(buff==null)continue;
            // 4fbbd0 -> 4fbc50 tests eligible source Buffs only. Recipient
            // discovery belongs to effect execution, not candidate admission.
            Vec2 pos=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(pos.X,pos.Y));
            if(target!=null&&!ET.StandalonePathing.Combat.NativeSpellStealRanking.ShouldReplace(ai,
                distance,best,threshold,Owner.World.AreEnemies(Owner,candidate),Owner.World.AreEnemies(Owner,target),
                Owner.World.SharedSpellsQuery(Owner,candidate),Owner.World.SharedSpellsQuery(Owner,target),
                buff.ObjectData?.GetInt("priority",0,0,0)??0,selectedBuff.ObjectData?.GetInt("priority",0,0,0)??0,
                buff.Permanent?0:buff.RemainingSeconds,selectedBuff.Permanent?0:selectedBuff.RemainingSeconds))continue;
            target=candidate;best=distance;selectedBuff=buff;
        }
        point=target?.Pos??default;
        return target!=null;
    }
    UnitLegacy FindRecipient(UnitLegacy target)
    {
        bool sourceAllied=Owner.World.AreAllied(Owner,target);
        var hexBuff=SelectStealableBuff(target) as RuntimeHexBuff;
        bool hex=hexBuff!=null;
        // 4eee40 passes the stealing caster's position to range enumeration.
        Vec2 center=hex?Owner.Pos:target.Pos;
        return RuntimeSpatialUnitQuery.Around(Owner.World,center,ConfiguredAreaOfEffect).Where(unit=>unit.Alive&&!unit.Removed
                // 4eee40 chooses the recipient side from Buff polarity.
                // Hex is negative even when type 4 allows stealing it from
                // an enemy, so its recipient must still be an enemy.
                &&(hex?Owner.World.AreEnemies(Owner,unit)
                    :Owner.World.AreAllied(Owner,unit)!=sourceAllied)
                // Ordinary Asps is magical: original 654740 rejects magic
                // immunity, while its ethereal gate permits this spell.
                &&(!hex||!unit.MagicImmune)
                &&(!hex||HexRecipientVisible(unit))
                // 661060's outer 0x10006 mask runs before 4f0930.
                // Its defaults require a living, vulnerable ground/air unit,
                // independently of the saved Hex source mask.
                &&(!hex||RuntimeHexAbility.CanTargetUsingRules(unit,Owner,
                    TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy
                    |TargetFlags.Alive|TargetFlags.Vulnerable,ignoreVisibility:true))
                // 4f0930 evaluates the saved source mask relative to Asps owner.
                // Visibility has a separate native gate, not part of this mask.
                &&(!hex||RuntimeHexAbility.CanTargetUsingRules(unit,Owner,
                    hexBuff.SourceTargetRules,ignoreVisibility:true))
                &&Vec2.Dist(unit.Pos,center)<=ConfiguredAreaOfEffect
                &&(sourceAllied?Owner.World.AreEnemies(Owner,unit):true))
            // 4f0930 minimizes existing Hex remaining time before distance.
            .OrderBy(unit=>hex?HexRemaining(unit):0)
            .ThenBy(unit=>Vec2.Dist(unit.Pos,center)).ThenBy(unit=>unit.SimulationId)
            .FirstOrDefault();
    }
    static float HexRemaining(UnitLegacy unit)
    {
        var buff=unit.GetAbility<RuntimeHexBuff>();
        return buff==null||buff.Permanent?0:buff.RemainingSeconds;
    }
    // Use the same observer mask, fog gate and independent 67c3f0 fallback
    // as other native target queries, including invisible vision donors.
    bool HexRecipientVisible(UnitLegacy unit)=>NativeOrderTargetVisibility.CanSee(Owner,unit);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        Buff buff=SelectStealableBuff(target);
        if(buff==null)return;
        UnitLegacy recipient=FindRecipient(target);
        if(recipient==null)
        {
            // Original 4eee40 removes the selected Hex when its recipient
            // search returns none. Auto validation 4fbc50 allows this dispel.
            if(buff is RuntimeHexBuff)target.RemoveAbility(buff);
            return;
        }
        if(buff is RuntimeHexBuff hex)
        {
            hex.TransferHexTo(recipient);
            return;
        }
        float remaining=buff.RemainingSeconds;
        target.RemoveAbility(buff);
        buff.Duration=Math.Max(World.TickSeconds,remaining);
        recipient.AddAbility(buff);
    }
}
