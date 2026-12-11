using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityRainOfFire（ANrf）：多波范围伤害并刷新持续燃烧。</summary>


public sealed class RuntimeRainOfFireAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    Vec2 _targetPoint;
    EntityRef<War3RainOfFire> _rain;
    War3RainOfFire Rain=>_rain.Entity;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>WaveCount*WaveInterval;
    public int WaveCount { get; private set; }
    public float DamagePerWave { get; private set; }
    public int ShardCount { get; private set; }
    public float WaveInterval { get; private set; }
    public float BuildingDamageFactor { get; private set; }
    public float BurnDamagePerSecond { get; private set; }
    public float MaximumDamagePerWave { get; private set; }
    public float BurnDuration { get; private set; }
    public string BurnBuffRawcode { get; private set; }="";
    public string EffectRawcode { get; private set; }="";
    public int CompletedWaves=>Rain?.Completed??0;

    public void RefreshRainOfFireData()
    {
        int level=Math.Max(1,Level);
        WaveCount=Math.Max(1,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0));
        DamagePerWave=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        ShardCount=Math.Clamp(RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataC",level,0),1,32);
        WaveInterval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Cast",level,0));
        BuildingDamageFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
        BurnDamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        MaximumDamagePerWave=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataF",level,float.PositiveInfinity));
        BurnDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        var buffs=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level)
            .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries
                |StringSplitOptions.TrimEntries);
        BurnBuffRawcode=buffs.FirstOrDefault()??"";
        if(BurnBuffRawcode.Length>4)BurnBuffRawcode=BurnBuffRawcode[..4];
        EffectRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"EfctID",level);
        if(EffectRawcode.Length>4)EffectRawcode=EffectRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)
            // Stock ANrf omits a target shape; its area damage also hits buildings.
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Structure;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshRainOfFireData();
    public override void OnLevelDown()=>RefreshRainOfFireData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        if(Rain!=null)War3RainOfFireOps.Stop(Rain);
        _targetPoint=point;
        _rain=War3RainOfFireOps.Begin(Owner.World,Owner,this,objects,point,
            Math.Max(0,ConfiguredAreaOfEffect),DamagePerWave,MaximumDamagePerWave,
            BuildingDamageFactor,BurnDamagePerSecond,BurnDuration,ShardCount,
            _allowedTargets,ResolveEffectArt(),BurnBuffRawcode,Math.Max(1,Level),
            WaveCount,WaveInterval);
        Owner.Flags|=UnitFlags.Channeling;
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        if(Rain?.Done==true)FinishChannel(interrupted:false);
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        // 49b220 subtracts future launches from remaining damage events;
        // already launched waves retain their delayed impacts.
        if(Rain!=null)War3RainOfFireOps.Stop(Rain);
    }

    void ApplyWave()
    {
        if(Owner?.World?.Scene is not { } scene)return;
        ET.EventSystem.Instance.Publish(scene,new ET.OpenWC3.War3RainOfFireWaveLanded
        {
            Caster=Owner,SourceAbility=this,Objects=objects,Point=_targetPoint,
            Radius=Math.Max(0,ConfiguredAreaOfEffect),Damage=DamagePerWave,Maximum=MaximumDamagePerWave,
            BuildingFactor=BuildingDamageFactor,BurnDamagePerSecond=BurnDamagePerSecond,
            BurnDuration=BurnDuration,Targets=_allowedTargets,BurnBuffRawcode=BurnBuffRawcode,
            Level=Math.Max(1,Level),
        });
    }



    string ResolveEffectArt()
    {
        BuffTypeData effect=objects?.GetBuff(EffectRawcode);
        if(effect==null)return "";
        foreach(string field in new[]{"EffectArt","Effectart","BuffArt","Buffart"})
        {
            string value=effect.GetString(field,"");
            if(!string.IsNullOrWhiteSpace(value)&&value!="_")
                return value.SplitConfig(',', StringSplitOptions.TrimEntries)[0];
        }
        return "";
    }
}



public sealed class RuntimeRainOfFireBuff : Buff
{
    readonly float damagePerSecond;
    public RuntimeRainOfFireBuff(float damagePerSecond) { this.damagePerSecond = damagePerSecond; _positive = false; }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Rain of Fire")??"Rain of Fire";
    public float DamagePerSecond=>damagePerSecond;
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    public override void OnTick(float dt)
    {
        float active=Math.Min(Math.Max(0,dt),RemainingSeconds);
        if(active>0&&Owner.Alive)
            Owner.TakeDamage(new DamageData
            {
                Source=Caster,Amount=damagePerSecond*active,
                AttackType=AttackType.Spells,DamageType=DamageType.Magic,
            });
        base.OnTick(dt);
    }
}
