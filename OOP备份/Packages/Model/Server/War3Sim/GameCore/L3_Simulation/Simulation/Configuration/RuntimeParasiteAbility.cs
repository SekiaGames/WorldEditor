using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityParasite（ANpa）：施加 DataA 每秒伤害 Buff，目标在持续时间内死亡时
/// 创建 DataE 个 UnitID 单位。地图脚本附加的瞬时伤害不在本模板重复执行。
/// </summary>


public sealed class RuntimeParasiteAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>RuntimeAbilityNumbers.ResolveBaseCode(ObjectData)=="ANpa";
    public float TechDurationBonus { get; set; }
    public float DamagePerSecond { get; private set; }
    public int SpawnCount { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SpawnUnitRawcode { get; private set; }="";
    public string ParasiteBuffRawcode { get; private set; }="";

    public void RefreshParasiteData()
    {
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        SpawnCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataE",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        SpawnUnitRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(SpawnUnitRawcode.Length>4)SpawnUnitRawcode=SpawnUnitRawcode[..4];
        ParasiteBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level).SplitConfig(',', StringSplitOptions.TrimEntries)[0];
        if(ParasiteBuffRawcode.Length>4)
            ParasiteBuffRawcode=ParasiteBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshParasiteData();
    public override void OnLevelDown()=>RefreshParasiteData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(!SupportsAutoCast||Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        bool ai=Owner.World.ComputerSpellAi(Owner.PlayerId);
        float radius=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(Owner.DefaultAcquisitionRange,
            CastRange,ai,Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        float damageBudget=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(NormalDuration,TechDurationBonus),DamagePerSecond);
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);float best=0;
        float castRadius=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(CastRange,Owner.CollisionSize);
        float threshold=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(castRadius,castRadius);
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.InCastRange(Owner,radius))
        {
            if(!CheckTarget(candidate,candidate.Pos)||Owner.DistanceTo(candidate)>radius
                ||candidate.Abilities.OfType<Buff>().Any(b=>b.Rawcode=="BNpa")
                ||ai&&candidate.Life>damageBudget)continue;
            Vec2 pos=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(pos.X,pos.Y));
            // Parasite +45c=1: farthest inside cast range, then nearest outside.
            bool inside=distance<=threshold,bestInside=best<=threshold;
            if(target!=null&&(inside==bestInside?(inside?distance<best:distance>=best):!inside))continue;
            target=candidate;best=distance;
        }
        point=target?.Pos??default;return target!=null&&CheckCanUse(target,point);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        foreach(RuntimeParasiteBuff existing in target.Abilities
                    .OfType<RuntimeParasiteBuff>()
                    .Where(buff=>ReferenceEquals(buff.SourceAbility,this))
                    .ToArray())
            target.RemoveAbility(existing);
        var buff=new RuntimeParasiteBuff(objects,DamagePerSecond,
            SpawnCount,SpawnUnitRawcode);
        BuffTypeData data=objects?.GetBuff(ParasiteBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(ParasiteBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(ParasiteBuffRawcode,ObjectData,
            Math.Max(1,Level));
        buff.Duration=target.IsHero?HeroDuration:NormalDuration;
        target.AddAbility(buff);
    }
}


public sealed class RuntimeParasiteBuff : Buff
{
    War3ObjectData _objects;
    float _damagePerSecond;
    int _spawnCount;
    string _spawnUnitRawcode;
    public RuntimeParasiteBuff(War3ObjectData objects,
    float damagePerSecond,int spawnCount,string spawnUnitRawcode) { _objects=objects; _damagePerSecond=damagePerSecond; _spawnCount=spawnCount; _spawnUnitRawcode=spawnUnitRawcode; _positive=false; }

    float _damageTimer=1;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Parasite")??"Parasite";
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    public override void OnTick(float dt)
    {
        _damageTimer-=Math.Max(0,dt);
        while(_damageTimer<=0&&Owner.Alive)
        {
            _damageTimer+=1;
            if(_damagePerSecond>0)Owner.TakeDamage(new DamageData
            {
                Source=Caster,Amount=_damagePerSecond,
                AttackType=AttackType.Spells,DamageType=DamageType.Magic,
            });
        }
        if(Owner.Alive)base.OnTick(dt);
    }
    public override void OnDeath()
    {
        base.OnDeath();
    }
}
