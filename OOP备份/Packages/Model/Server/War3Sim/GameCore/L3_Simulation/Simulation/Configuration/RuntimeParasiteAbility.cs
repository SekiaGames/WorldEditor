using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityParasite（ANpa）：施加 DataA 每秒伤害 Buff，目标在持续时间内死亡时
/// 创建 DataE 个 UnitID 单位。地图脚本附加的瞬时伤害不在本模板重复执行。
/// </summary>


public sealed class RuntimeParasiteAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>RuntimeAbilityNumbers.ResolveBaseCode(ObjectData)=="ANpa";
    public float TechDurationBonus
    {
        get => ParasiteAbilitySystem.TechDurationBonus(this);
        set => ParasiteAbilitySystem.SetTechDurationBonus(this, value);
    }
    public float DamagePerSecond=>ParasiteAbilitySystem.DamagePerSecond(this);
    public int SpawnCount=>ParasiteAbilitySystem.SpawnCount(this);
    public float NormalDuration=>ParasiteAbilitySystem.NormalDuration(this);
    public float HeroDuration=>ParasiteAbilitySystem.HeroDuration(this);
    public string SpawnUnitRawcode=>ParasiteAbilitySystem.SpawnUnitRawcode(this);
    public string ParasiteBuffRawcode=>ParasiteAbilitySystem.BuffRawcode(this);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        ParasiteAbilitySystem.CheckCanTarget(this,target,point);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)=>
        ParasiteAbilitySystem.TryAcquireAutoCastTarget(this,out target,out point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        ParasiteAbilitySystem.Apply(this,target,point,objects);
}


public sealed class RuntimeParasiteBuff : Buff
{
    public RuntimeParasiteBuff(War3ObjectData objects,
    float damagePerSecond,int spawnCount,string spawnUnitRawcode)
    {
        Objects=objects;
        InitialDamagePerSecond=damagePerSecond;
        InitialSpawnCount=spawnCount;
        InitialSpawnUnitRawcode=spawnUnitRawcode;
        _positive=false;
    }

    internal War3ObjectData Objects { get; }
    internal float InitialDamagePerSecond { get; }
    internal int InitialSpawnCount { get; }
    internal string InitialSpawnUnitRawcode { get; }
    public float DamagePerSecond=>ParasiteBuffSystem.DamagePerSecond(this);
    public int SpawnCount=>ParasiteBuffSystem.SpawnCount(this);
    public string SpawnUnitRawcode=>ParasiteBuffSystem.SpawnUnitRawcode(this);
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Parasite")??"Parasite";
    protected override void OnBuffAdd()=>ParasiteBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove() { }
}
