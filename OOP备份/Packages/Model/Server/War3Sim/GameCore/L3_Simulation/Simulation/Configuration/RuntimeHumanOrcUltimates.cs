using System;
using System.Collections.Generic;
using System.Linq;
using NativeSpatialMath=ET.StandalonePathing.Sim.CantPathSearchPoint;
namespace ET.OpenWC3.Game;

/// <summary>暗影猎手巫毒（AOvd）：引导期间使范围内友军（施法者除外）无敌并魔免。</summary>


public sealed class RuntimeBigBadVoodooAbility(War3ObjectData objects=null) : Ability
{
    UnitVoodooField State()=>Owner?.EcsUnit?.GetComponent<UnitVoodooField>();
    UnitVoodooField Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitVoodooField>()??u.AddComponent<UnitVoodooField>();}return s;}
    float Remaining{get=>State()?.Remaining??0;set{var s=Ensure();if(s!=null)s.Remaining=value;}}
    float ScanRemaining{get=>State()?.ScanRemaining??0;set{var s=Ensure();if(s!=null)s.ScanRemaining=value;}}
    float RefreshRemaining{get=>State()?.RefreshRemaining??0;set{var s=Ensure();if(s!=null)s.RefreshRemaining=value;}}
    HashSet<UnitLegacy> RangeMembers{get=>State()?.RangeMembers??new HashSet<UnitLegacy>();set{var s=Ensure();if(s!=null)s.RangeMembers=value;}}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override float ExpectedChannelDuration=>Duration;
    public float Duration { get; private set; }

    public void RefreshBigBadVoodooData()
    {
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",Math.Max(1,Level),0));
    }
    public override void OnLevelUp()=>RefreshBigBadVoodooData();
    public override void OnLevelDown()=>RefreshBigBadVoodooData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        Remaining=Duration;
        ScanRemaining=.25f;
        RefreshRemaining=.5f;
        RangeMembers.Clear();
        Owner.Flags|=UnitFlags.Channeling;
        // RangeListener registration schedules its first query at now + .25;
        // it does not synchronously grant protection during SpellEffect.
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        Remaining-=Math.Max(0,dt);
        if(Remaining<=1e-6f){FinishChannel(false);return;}
        ScanRemaining-=Math.Max(0,dt);
        RefreshRemaining-=Math.Max(0,dt);
        if(ScanRemaining<=1e-6f)
        {
            ScanRemaining+=.25f;
            bool force=RefreshRemaining<=1e-6f;
            if(force)RefreshRemaining+=.5f;
            RefreshProtectedUnits(force);
        }
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        Remaining=0;
        RangeMembers.Clear();
    }

    void RefreshProtectedUnits(bool force)
    {
        if(Owner?.World==null)return;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        var members=RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,radius+Math.Max(1,Owner.World.MaximumCollisionRadiusForQuery)).Where(unit=>radius>0&&unit.Alive&&!unit.Removed
            &&InProtectionRange(unit,radius)).ToHashSet();
        TargetFlags targets=HasConfiguredTargets?ConfiguredTargets:
            TargetFlags.Self|TargetFlags.Player|TargetFlags.Ally|TargetFlags.Alive|TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Vulnerable|TargetFlags.Invulnerable;
        // 562cb0 uses inherited 3e1080: the configured mask is checked before
        // the Voodoo-specific unit gate. Stock targs excludes structures;
        // custom masks may include them or select another relationship.
        // 5657f0 rejects the state set by 56f210 -> 471800 on a channel source;
        // 570e70 -> 46e560 clears it. Other channeling heroes are excluded too.
        var eligible=members.Where(unit=>unit!=Owner&&!unit.State.Channeling
            &&(force||!RangeMembers.Contains(unit))
            &&unit.CanBeTargetedBy(Owner,targets,useHeroSpellRules:true))
            .ToHashSet();
        foreach(UnitLegacy unit in eligible)
        {
            var existing=unit.GetAbility<RuntimeVoodooBuff>();
            if(existing!=null){existing.Caster=Owner;existing.RefreshProtection();continue;}
            var buff=new RuntimeVoodooBuff();
            var data=objects?.GetBuff("BOvd");
            if(data!=null)buff.BindBuffObjectData("BOvd",data,1,Owner,this);
            else buff.BindObjectData("BOvd",null,1);
            buff.Caster=Owner;buff.SourceAbility=this;
            buff.ApplyDuration(1,1);
            unit.AddAbility(buff);
        }
        RangeMembers.Clear();
        RangeMembers.UnionWith(members);
    }

    bool InProtectionRange(UnitLegacy target,float radius)
    {
        // 676e70 -> 03f100 -> 10c640 stores max(collision size,1)/32.
        // RangeListener 10b210 adds that extent to its radius and compares
        // squared distances strictly, using the engine's software floats.
        float reach=NativeSpatialMath.NativeAdd(radius/32,
            Math.Max(1,target.CollisionSize)/32);
        float dx=NativeSpatialMath.NativeAdd(target.Pos.X/32,-Owner.Pos.X/32);
        float dy=NativeSpatialMath.NativeAdd(target.Pos.Y/32,-Owner.Pos.Y/32);
        float squared=NativeSpatialMath.NativeAdd(
            NativeSpatialMath.NativeMultiply(dx,dx),NativeSpatialMath.NativeMultiply(dy,dy));
        return NativeSpatialMath.NativeMultiply(reach,reach)>squared;
    }
}

/// <summary>CBuffVoodoo: one shared, one-second protection refreshed by any source.</summary>


public sealed class RuntimeVoodooBuff : Buff
{
public RuntimeVoodooBuff() { _magic=false; }
    public override string Name=>ObjectData?.GetString("Bufftip","Voodoo")??"Voodoo";
    public void RefreshProtection()
    {
        ApplyDuration(1,1);
        RefreshExpiration();
    }
    protected override void OnBuffAdd()
    {
        Owner.AddState(StateModType.Invulnerable);
        Owner.AddState(StateModType.MagicImmune);
    }
    protected override void OnBuffRemove()
    {
        Owner.RemoveState(StateModType.Invulnerable);
        Owner.RemoveState(StateModType.MagicImmune);
    }
}

/// <summary>先知地震（AOeq）：持续减速范围内地面敌军并伤害敌方建筑。</summary>


public sealed class RuntimeEarthquakeAbility(War3ObjectData objects=null) : Ability
{
    UnitEarthquakeChannel State()=>Owner?.EcsUnit?.GetComponent<UnitEarthquakeChannel>();
    UnitEarthquakeChannel Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitEarthquakeChannel>()??u.AddComponent<UnitEarthquakeChannel>();}return s;}
    Vec2 Point{get=>State()?.Point??default;set{var s=Ensure();if(s!=null)s.Point=value;}}
    float Remaining{get=>State()?.Remaining??0;set{var s=Ensure();if(s!=null)s.Remaining=value;}}
    float TickRemaining{get=>State()?.TickRemaining??0;set{var s=Ensure();if(s!=null)s.TickRemaining=value;}}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>Duration;
    public float Duration { get; private set; }
    public float ActivationDelay { get; private set; }
    public float EffectInterval { get; private set; }
    public float BuildingDamagePerSecond { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float Radius { get; private set; }

    public void RefreshEarthquakeData()
    {
        int level=Math.Max(1,Level);
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,0)));
        // Game.dll 5b8950 delays effect creation by DataA; 5b37b0 then
        // schedules each following effect pulse at one second.
        ActivationDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        EffectInterval=1;
        BuildingDamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        MoveSpeedReduction=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0),0,1);
        Radius=Math.Max(0,ConfiguredAreaOfEffect);
        if(Radius<=0)Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
    }
    public override void OnLevelUp()=>RefreshEarthquakeData();
    public override void OnLevelDown()=>RefreshEarthquakeData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        Point=point;
        Remaining=Duration;
        TickRemaining=ActivationDelay;
        Owner.Flags|=UnitFlags.Channeling;
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        Remaining-=Math.Max(0,dt);
        TickRemaining-=Math.Max(0,dt);
        while(TickRemaining<=1e-6f&&Remaining>0)
        {
            TickRemaining+=EffectInterval;
            StepEffect();
        }
        if(Remaining<=0)FinishChannel(false);
    }

    void StepEffect()
    {
        World world=Owner?.World;
        if(world==null)return;
        // 地面震荡视觉: 每跳在中心刷一圈地面 ring(原版地震有持续地面裂纹)。
        string groundArt=AreaEffectArts.FirstOrDefault()
            ??SpecialArts.FirstOrDefault()
            ??@"Abilities\Spells\Orc\WarStomp\WarStompCaster.mdx";
        world.AddSpecialEffect(groundArt,Point,lifeSpan:EffectInterval*2);
        // 保留现有地形视觉辅助；其半径/持续时间独立于每秒伤害事件。
        // 原版连续地形震动的参数和生命周期另行核对。
        if(Radius>0)
            TerrainDeformationTrigger.Crater(world,Point,Radius);
        using var query=RuntimeSpatialUnitQuery.RentAround(world,Point,Radius);
        var targets=query.Units;int count=0;
        for(int i=0;i<targets.Count;i++)
        {
            UnitLegacy unit=targets[i];
            if(unit.Alive&&!unit.Removed&&!unit.Invulnerable&&!unit.Untargetable
                &&world.AreEnemies(Owner,unit)&&Vec2.Dist(unit.Pos,Point)<=Radius)targets[count++]=unit;
        }
        targets.RemoveRange(count,targets.Count-count);
        foreach(UnitLegacy unit in targets)
        {
            if(unit.IsBuilding)
            {
                if(BuildingDamagePerSecond>0)unit.TakeDamage(new DamageData
                {
                    Source=Owner,Amount=BuildingDamagePerSecond*EffectInterval,
                    AttackType=AttackType.Spells,DamageType=DamageType.Universal,
                });
                continue;
            }
            if(unit.MovementType==MovementType.Fly)continue;
            // 5bb2b0 searches the hardcoded BOeq key across all sources.
            RuntimeEarthquakeBuff existing=unit.Abilities
                .OfType<RuntimeEarthquakeBuff>()
                .FirstOrDefault(buff=>buff.Rawcode=="BOeq");
            if(existing!=null)
            {
                existing.RefreshSlow(MoveSpeedReduction);
                continue;
            }
            var slow=new RuntimeEarthquakeBuff(this,MoveSpeedReduction)
            {
                Duration=EffectInterval*2,
            };
            slow.BindBuffObjectData("BOeq",objects?.GetBuff("BOeq"),Math.Max(1,Level),Owner,this);
            slow.Duration=2;slow.Permanent=false;
            unit.AddAbility(slow);
        }
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        // The timed BOeq recipient outlives the region until its last
        // two-second refresh expires; ending one source must not erase another.
        Remaining=0;
    }
}


public sealed class RuntimeEarthquakeBuff : Buff
{
    RuntimeEarthquakeAbility _sourceAbility;
    float _moveSpeedReduction;
    public RuntimeEarthquakeBuff(
    RuntimeEarthquakeAbility sourceAbility,float moveSpeedReduction) { _sourceAbility=sourceAbility; _moveSpeedReduction=moveSpeedReduction; _positive=false;  _reduction=_moveSpeedReduction;}

    float _appliedMove;
    float _reduction;
    public float MoveSpeedReduction=>_reduction;
    public RuntimeEarthquakeAbility Earthquake=>_sourceAbility;
    public void RefreshSlow(float reduction)
    {
        Owner.SpeedBonus+=_appliedMove;
        _reduction=reduction;_appliedMove=Owner.MoveSpeedBase*reduction;
        Owner.SpeedBonus-=_appliedMove;
        Duration=2;Permanent=false;RefreshExpiration();
    }
    public override string Name=>"Earthquake";
    protected override void OnBuffAdd()
    {
        _appliedMove=Owner.MoveSpeedBase*_reduction;
        Owner.SpeedBonus-=_appliedMove;
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_appliedMove;
        _appliedMove=0;
    }
}


/// <summary>大法师群体传送（AHmt）：引导后把附近合法友军和施法者移到友军目标处。</summary>

public sealed class RuntimeMassTeleportAbility : Ability
{
    UnitLegacy Destination;
    float Remaining;
    bool DestinationLocked;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override float ExpectedChannelDuration=>CastingDelay;
    public int NumberOfUnitsTeleported { get; private set; }
    public float CastingDelay { get; private set; }
    public bool UseTeleportClustering { get; private set; }

    public void RefreshMassTeleportData()
    {
        int level=Math.Max(1,Level);
        NumberOfUnitsTeleported=RuntimeAbilityNumbers.ConvertFloatMiniToInt(
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        CastingDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        UseTeleportClustering=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,0)!=0;
    }
    public override void OnLevelUp()=>RefreshMassTeleportData();
    public override void OnLevelDown()=>RefreshMassTeleportData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target?.Alive==true&&!target.Removed&&!ReferenceEquals(target,Owner)
            // AHmt 3E1900 rejects target +60 bit 200 (channel occupancy).
            &&!target.State.Channeling
            &&(Owner.World?.AreAllied(Owner,target)??target.Team==Owner.Team);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        Destination=target;
        Remaining=CastingDelay;
        Owner.Flags|=UnitFlags.Channeling;
        if(target!=Owner)
        {
            // 3EB760 marks both source and destination occupied (+60 bit200).
            target.Flags|=UnitFlags.Channeling;
            target.AddState(StateModType.Stun);
            DestinationLocked=true;
        }
        if(Remaining<=0)CompleteTeleport();
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        if(Destination?.Alive!=true||Destination.Removed)
        {
            FinishChannel(true);
            return;
        }
        Remaining-=Math.Max(0,dt);
        if(Remaining<=0)CompleteTeleport();
    }

    void CompleteTeleport()
    {
        World world=Owner?.World;
        if(world==null||Destination?.Alive!=true)
        {
            FinishChannel(true);
            return;
        }
        // 3F0020 clears the source occupancy, then calls 3E1D10 on the
        // source itself before collecting passengers. Recheck traits at this
        // boundary: a source hidden or made Locust during the delay cannot move.
        if(Owner.ExplicitlyHidden||Owner.GetAbility<RuntimeLocustAbility>()!=null)
        {
            FinishChannel(true);
            return;
        }
        Vec2 source=Owner.Pos,destination=Destination.Pos;
        // 3F0020 converts DataA, then subtracts the caster from the unsigned
        // passenger budget. Non-positive integer counts therefore do not cap.
        uint budget=unchecked((uint)NumberOfUnitsTeleported-1u);
        int count=budget>int.MaxValue?int.MaxValue:(int)budget;
        UnitLegacy[] passengers=RuntimeSpatialUnitQuery.Around(world,source,Math.Max(0,ConfiguredAreaOfEffect)).Where(unit=>unit!=Owner&&unit.Alive&&!unit.Removed
                // Candidate callback 41BDC0 -> 3D8FE0 -> 3E1D10 rejects channel occupancy.
                &&!unit.State.Channeling
                // ShowUnit(false) sets +20 bit1; 3E1D10 rejects ordinary hidden passengers.
                &&!unit.ExplicitlyHidden
                // 3E1D10 calls 66E460(1): ordinary PauseUnit occupancy excludes passengers.
                &&!unit.State.ExplicitlyPaused
                // 3E1D10 queries the Aloc ability family at completion.
                &&unit.GetAbility<RuntimeLocustAbility>()==null
                &&unit.PlayerId==Owner.PlayerId&&!unit.IsBuilding
                // 3F0020 enumerates with native mask 40303006: ground/air,
                // self/player, both vulnerability states, nonancient.
                &&unit.CanBeTargetedBy(Owner,TargetFlags.Ground|TargetFlags.Air
                    |TargetFlags.Self|TargetFlags.Player|TargetFlags.Vulnerable
                    |TargetFlags.Invulnerable|TargetFlags.NonAncient,ignoreVisibility:true,useHeroSpellRules:true)
                &&Vec2.Dist(unit.Pos,source)<=Math.Max(0,ConfiguredAreaOfEffect))
            .ToArray();
        // 3F0020 sorts only when the candidate collection exceeds the budget.
        // 3D8FE0 builds the keys and 3DDC80 compares hero/level descending,
        // integer squared distance ascending, then native identity descending.
        if(passengers.Length>count)
            passengers=passengers.OrderByDescending(unit=>unit.IsHero)
                .ThenByDescending(unit=>unit.IsHero?unit.GetAbility<Hero>()?.HeroLevel??1:unit.TypeLevel)
                .ThenBy(unit=>PassengerDistanceKey(source,unit.Pos))
                .ThenByDescending(unit=>unit.SimulationId).Take(count).ToArray();
        Teleport(Owner,FindClearLanding(world,Owner,destination));
        for(int index=0;index<passengers.Length;index++)
        {
            UnitLegacy unit=passengers[index];
            Vec2 landing=UseTeleportClustering
                ?destination+ClusterOffset(index,unit.CollisionSize)
                :destination+(unit.Pos-source);
            unit.CancelOrders();
            Teleport(unit,FindClearLanding(world,unit,landing));
        }
        FinishChannel(false);
    }

    static int PassengerDistanceKey(Vec2 source,Vec2 point)
    {
        uint x=FloatMiniAdd(BitConverter.SingleToUInt32Bits(source.X),BitConverter.SingleToUInt32Bits(point.X)^0x80000000u);
        uint y=FloatMiniAdd(BitConverter.SingleToUInt32Bits(source.Y),BitConverter.SingleToUInt32Bits(point.Y)^0x80000000u);
        uint squared=FloatMiniAdd(FloatMiniMultiply(x,x),FloatMiniMultiply(y,y));
        return RuntimeAbilityNumbers.ConvertFloatMiniToInt(BitConverter.UInt32BitsToSingle(squared));
    }

    // The ranking callback uses 0528B0/0527E0/0529D0, which truncate mantissas
    // rather than round like CLR floating point arithmetic.
    static uint FloatMiniAdd(uint a,uint b)
    {
        unchecked
        {
            uint ae=a&0x7f800000,be=b&0x7f800000;
            if(ae==0)return b;
            if(be==0)return a;
            int av=(int)(((a&0x7fffff)|0x800000)*2),bv=(int)(((b&0x7fffff)|0x800000)*2);
            if((a&0x80000000)!=0)av=-av;
            if((b&0x80000000)!=0)bv=-bv;
            int diff=(int)(be-ae);
            if(diff<=0)
            {
                if(diff<-0xb7fffff)return a;
                bv>>=(int)((ae-be)>>23)&31;
            }
            else
            {
                if(diff>0xb7fffff)return b;
                av>>=(diff>>23)&31;ae=be;
            }
            int sum=av+bv;
            if(sum==0)return 0;
            uint magnitude=(uint)(sum<0?-sum:sum);
            int leading=System.Numerics.BitOperations.LeadingZeroCount(magnitude),shift=8-leading;
            uint normalized=shift<0?magnitude<<((-shift)&31):magnitude>>(shift&31);
            return (uint)((7-leading)*0x800000)+ae|(normalized&0x7fffff)|((uint)sum&0x80000000);
        }
    }

    static uint FloatMiniMultiply(uint a,uint b)
    {
        unchecked
        {
            uint ae=a&0x7f800000,be=b&0x7f800000,am=a&0x7fffff,bm=b&0x7fffff,sign=(a^b)&0x80000000;
            if(am!=0&&bm!=0)
            {
                ulong product=(ulong)((am|0xff800000)<<8)*((bm|0xff800000)<<8);
                uint high=(uint)(product>>32);int exponent=(int)(ae+0xc0800000+be);
                uint result=((high>>(int)(product>>63))>>7)&0x7fffff;
                result|=(uint)(((int)high>>31)*-0x800000+exponent)|sign;
                return result&~(uint)((exponent-0x800000)>>31);
            }
            if(ae==0||be==0)return 0;
            uint e=ae+be+0xc0800000;
            return (e|am|bm|sign)&~(uint)((int)(e-0x800000)>>31);
        }
    }

    // internal: 黑暗召唤(AUds)复用同一套落点与瞬移逻辑, 不另造一份。
    internal static Vec2 ClusterOffset(int index,float collision)
    {
        int ring=index/8+1,slot=index%8;
        float radius=ring*Math.Max(48,collision*2);
        float angle=slot*MathF.Tau/8f;
        return new Vec2(MathF.Cos(angle),MathF.Sin(angle))*radius;
    }

    internal static void Teleport(UnitLegacy unit,Vec2 point)
    {
        unit.Pos=point;
        unit.TeleportVersion++;
    }

    internal static Vec2 FindClearLanding(World world,UnitLegacy unit,Vec2 desired)
    {
        bool IsClear(Vec2 point)
        {
            if(world.Terrain!=null&&unit.MovementType!=MovementType.Fly
                &&!world.Terrain.IsPathable(point.X,point.Y,
                    unit.MovementType,unit.CollisionSize))return false;
            return RuntimeSpatialUnitQuery.Around(world,point,CollisionSystem.PhysicalRadius(unit.CollisionSize)+War3CollisionState.MaxCollisionRadius+4f).All(other=>ReferenceEquals(other,unit)
                ||!other.Alive||other.Removed
                ||!CollisionSystem.PhysicalOverlaps(point,unit.CollisionSize,
                    other.Pos,other.CollisionSize,4f));
        }

        if(IsClear(desired))return desired;
        float spacing=Math.Max(32f,
            CollisionSystem.PhysicalRadius(unit.CollisionSize)*2+8f);
        for(int ring=1;ring<=24;ring++)
        {
            int slots=Math.Max(8,ring*8);
            for(int slot=0;slot<slots;slot++)
            {
                float angle=slot*MathF.Tau/slots;
                Vec2 candidate=desired+new Vec2(MathF.Cos(angle),MathF.Sin(angle))
                    *(ring*spacing);
                if(IsClear(candidate))return candidate;
            }
        }
        return desired;
    }

    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        base.OnRemove();
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        if(DestinationLocked&&Destination!=null)
        {
            Destination.Flags&=~UnitFlags.Channeling;
            Destination.RemoveState(StateModType.Stun);
        }
        DestinationLocked=false;
        Destination=null;
        Remaining=0;
    }
}
