using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityDoom（ANdo）：不可自动驱散的沉默、周期伤害和死亡召唤。</summary>


public sealed class RuntimeDoomAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeDoomAbility(War3ObjectData objects) { this.objects = objects;  }
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DamagePerSecond { get; private set; }
    public int SummonCount { get; private set; }
    public float SummonedUnitDuration { get; private set; }
    public int MaximumCreepLevel { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";
    public string DoomBuffRawcode { get; private set; }="";

    public void RefreshDoomData()
    {
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        int configuredSummonCount=Math.Max(0,(int)RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        SummonedUnitDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        MaximumCreepLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataD",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        SummonedUnitRawcode=TrimRawcode(RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level));
        // 5b7da0 converts DataB to the death callback's count (+110).
        // The ANdo rawcode has no separate zero-count fallback.
        SummonCount=string.IsNullOrWhiteSpace(SummonedUnitRawcode)?0:configuredSummonCount;
        DoomBuffRawcode=TrimRawcode(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    static string TrimRawcode(string value)=>
        value?.Length>4?value[..4]:value??"";
    public override void OnLevelUp()=>RefreshDoomData();
    public override void OnLevelDown()=>RefreshDoomData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true
        &&!target.IsHero
        &&(target.PlayerId is >=0 and <12||MaximumCreepLevel<=0
            ||target.TypeLevel<=MaximumCreepLevel)
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        foreach(RuntimeDoomBuff existing in target.Abilities
                    .OfType<RuntimeDoomBuff>()
                    .Where(buff=>buff.Rawcode.Equals(DoomBuffRawcode,
                        StringComparison.OrdinalIgnoreCase)).ToArray())
            target.RemoveAbility(existing);
        var buff=new RuntimeDoomBuff(objects,DamagePerSecond,SummonCount,
            SummonedUnitRawcode,SummonedUnitDuration,Owner.PlayerId,Owner.Team){Caster=Owner,SourceAbility=this};
        BuffTypeData data=objects?.GetBuff(DoomBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(DoomBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(DoomBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.ApplyDuration(NormalDuration,HeroDuration);
        target.AddAbility(buff);
    }
}


public sealed class RuntimeDoomBuff : Buff
{
    readonly War3ObjectData _objects;
    internal readonly float _damagePerSecond;
    readonly int _summonCount;
    readonly string _summonedUnitRawcode;
    readonly float _summonedUnitDuration;
    readonly int? _summonPlayerOverride;
    readonly int? _summonTeamOverride;
    public RuntimeDoomBuff(War3ObjectData objects,float damagePerSecond,
    int summonCount,string summonedUnitRawcode,float summonedUnitDuration,
    int? summonPlayer=null,int? summonTeam=null) { _objects=objects; _damagePerSecond=damagePerSecond; _summonCount=summonCount; _summonedUnitRawcode=summonedUnitRawcode; _summonedUnitDuration=summonedUnitDuration; _summonPlayerOverride=summonPlayer; _summonTeamOverride=summonTeam; _magic=false; }

    internal War3ObjectData Objects=>_objects;
    internal float DamagePerSecond=>_damagePerSecond;
    internal int SummonCount=>_summonCount;
    internal string SummonedUnitRawcode=>_summonedUnitRawcode;
    internal float SummonedUnitDuration=>_summonedUnitDuration;
    internal int? SummonPlayerOverride=>_summonPlayerOverride;
    internal int? SummonTeamOverride=>_summonTeamOverride;
    public override bool AutoDispel=>false;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Doom")??"Doom";
    protected override void OnBuffAdd()=>DoomBuffSystem.OnBuffAdd(this);
    public override void OnAdd()
    {
        base.OnAdd();
        DoomBuffSystem.OnAdd(this);
    }
    protected override void OnBuffRemove()=>DoomBuffSystem.OnBuffRemove(this);
    public override void OnDeath()
    {
        DoomBuffSystem.OnDeath(this);
        base.OnDeath();
    }
    internal void RefreshDoomExpiration()=>RefreshExpiration(roundUp:true);
}
