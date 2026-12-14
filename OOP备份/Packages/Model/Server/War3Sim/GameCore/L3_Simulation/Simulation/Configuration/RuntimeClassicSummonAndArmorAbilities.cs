using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

public sealed class RuntimeDarkPortalAbility(War3ObjectData objects) : Ability
{
    string[] UnitIds=>GetLevelString("DataA",0)
        .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
        .Where(id=>id.Length>=4).Select(id=>id[..4]).ToArray();
    EntityRef<War3DarkPortalOpening> _opening;
    internal EntityRef<War3DarkPortalOpening> Opening{get=>_opening;set=>_opening=value;}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public int MinimumSummonCount=>Math.Max(0,GetLevelInt("DataB",0,0));
    public int MaximumSummonCount=>Math.Max(MinimumSummonCount,GetLevelInt("DataC",0,MinimumSummonCount));
    public float SummonDelay=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>DarkPortalAbilitySystem.OnEffect(this,target,point);

    public override void OnRemove()
    {
        War3DarkPortalOpeningOps.Cancel(_opening.Entity);
        base.OnRemove();
    }
    internal void DeliverSummons(World world,Vec2 point)
    {
        string[] units=UnitIds;
        if(Owner?.World!=world||Owner.Removed||units.Length==0)return;
        int count=MinimumSummonCount==MaximumSummonCount?MinimumSummonCount
            :Owner.World.Rng.Next(MinimumSummonCount,MaximumSummonCount+1);
        // 4bb710 reads the current level, pool and source player at delivery.
        // Its player/facing values then remain fixed throughout this batch.
        int player=Owner.PlayerId,team=Owner.Team;
        float facing=Owner.Facing;
        for(int i=0;i<count;i++)
        {
            string unitId=units.Length==1?units[0]:units[world.Rng.Next(units.Length)];
            if(RuntimeAbilityFactory.SpawnSummoned(objects,Owner,unitId,point,0,null,facing,null,true,false,player,team,null)==null)break;
        }
    }

}

public sealed class RuntimeRainOfChaosAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    internal RuntimeInfernoAbility _inferno;
    internal EntityRef<War3RainOfChaos> _activeRain;
    internal double _endAt;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>ChannelDuration;
    public int InfernalCount=>Math.Max(0,RuntimeAbilityNumbers.ConvertFloatMiniToInt(
        GetLevelFloat("DataB",0,1)));
    public float ImpactInterval=>Math.Max(0,GetLevelFloat("Dur",0,0));
    // 4d29f0 stores trunc(DataB) * Dur + .01 in the channel duration.
    public float ChannelDuration=>ET.StandalonePathing.Core.NativeSoftFloat.Add(
        ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(InfernalCount,ImpactInterval),.01f);
    /// <summary>★ D-16: 物编 EfctID(RainOfChaos=XErc) 指定的落点爆炸美术候选路径。</summary>
    public IReadOnlyList<string> ImpactEffectArts
    {
        get
        {
            IReadOnlyList<string> arts=War3EffectArtResolver.Candidates(
                ReadEffectRawcode(ObjectData,Math.Max(1,Level)));
            return arts.Count==0&&EffectArts.Count>0?EffectArts:arts;
        }
    }
    string InfernoAbilityId
    {
        get
        {
            string rawcode=GetLevelString("DataA",0);
            return rawcode.Length>4?rawcode[..4]:rawcode;
        }
    }
    internal void SyncInferno()
    {
        int level=Math.Max(1,Level);
        AbilityTypeData infernoData=objects?.GetAbility(InfernoAbilityId);
        if(infernoData==null)
        {
            _inferno=null;
            return;
        }
        _inferno=new RuntimeInfernoAbility(objects);
        _inferno.BindObjectData(InfernoAbilityId,infernoData,
            Math.Clamp(level,1,Math.Max(1,RuntimeAbilityNumbers.ReadInt(
                infernoData,"levels",1,1))),false);
    }
    static string ReadEffectRawcode(IRuntimeObjectData data,int level)
    {
        foreach(string field in new[]{"EfctID","EffectID","aeff"})
        {
            string value=RuntimeAbilityNumbers.ReadString(data,field,level);
            if(!string.IsNullOrWhiteSpace(value)&&value!="-")
                return value.Length>=4?value[..4]:value;
        }
        return "";
    }
    public override void OnAdd()=>SyncInferno();
    public override void OnLevelUp()=>SyncInferno();
    public override void OnLevelDown()=>SyncInferno();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>RainOfChaosAbilitySystem.OnEffect(this,target,point);

    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    internal void ClearRain()
    {
        if(_activeRain.Entity!=null)War3RainOfChaosOps.Cancel(_activeRain.Entity);
        _activeRain=default;
    }
    protected override void OnCastFinished(bool interrupted,bool successful)=>ClearRain();
    public override void OnDeath(){ClearRain();base.OnDeath();}
    public override void OnRemove(){CancelCast();ClearRain();base.OnRemove();}
}

/// <summary>CAbilitySpiritOfVengeance（AEsv）：召唤携带 Avng 的复仇天神。</summary>

public sealed class RuntimeVengeanceAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int SummonCount=>Math.Max(0,GetLevelInt("DataA",0,1));
    public float SummonedUnitDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public string SummonedUnitRawcode=>NormalizeRawcode(GetLevelString("UnitID",0));
    public string BuffRawcode=>NormalizeRawcode(GetLevelString("BuffID",0));
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>VengeanceAbilitySystem.OnEffect(this,target,point);

    static string NormalizeRawcode(string value)=>string.IsNullOrWhiteSpace(value)
        ||value=="-"?"":value.Length>4?value[..4]:value;
}

/// <summary>CAbilityVengeance（Avng）：每具尸体生成两组召唤物，按来源限制魂数。</summary>

public sealed class RuntimeSpiritOfVengeanceAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool SupportsAutoCast=>true;
    public int SummonCount=>Math.Max(0,ReadCount("DataA"));
    public int SecondarySummonCount=>Math.Max(0,ReadCount("DataB"));
    public int MaximumSpirits=>ReadCount("DataE");
    public bool KillOnSourceDeath=>GetLevelFloat("DataF",0,0)!=0;
    public float SummonedUnitDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,SummonedUnitDuration));
    // Avng 的产物 rawcode 位于 DataC；AEsv 的第一层产物才使用 UnitID。
    public string SummonedUnitRawcode=>TruncateRawcode(GetLevelString("DataC",0));
    public string SecondaryUnitRawcode=>TruncateRawcode(GetLevelString("DataD",0));
    public string BuffRawcode=>TruncateRawcode(GetLevelString("BuffID",0));
    public int ActiveSpiritCount=>OwnedSpirits().Count();
    int ReadCount(string field)=>RuntimeAbilityNumbers.ConvertFloatMiniToInt(GetLevelFloat(field,0,0));
    static string TruncateRawcode(string value)=>value.Length>4?value[..4]:value;
    // Inherited +478=527150: admit the whole batch; do not partially fill a cap.
    bool HasCapacity=>ActiveSpiritCount+SummonCount+SecondarySummonCount<=MaximumSpirits;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>SpiritOfVengeanceAbilitySystem.OnEffect(this,target,point);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&Owner?.World!=null&&HasCapacity&&EligibleCorpses().Any();
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;
        point=Owner?.Pos??default;
        return AutoCastActive&&Owner?.Alive==true&&CheckCanUse(null,point);
    }
    public int CountEligibleCorpses()=>EligibleCorpses().Count();

    IEnumerable<UnitLegacy> OwnedSpirits()=>Owner?.World==null?Enumerable.Empty<UnitLegacy>():
        Owner.World.Units.Where(unit=>unit.Alive&&!unit.Removed
            &&War3UnitBridge.FindTimedLife(unit) is { CasterId: var casterId }
            &&casterId==Owner.SimulationId);
    void KillSpirits()
    {
        // 541000 -> 541080: source-linked Bvng, unit +124 zero life, no killer.
        foreach(UnitLegacy unit in OwnedSpirits().ToArray())unit.Death.QueueZeroLife019F();
    }
    public override void OnDeath(){if(KillOnSourceDeath)KillSpirits();base.OnDeath();}
    public override void OnRemove(){CancelCast();KillSpirits();base.OnRemove();}
    internal IEnumerable<UnitLegacy> EligibleCorpses()=>Owner?.World==null
        ?Enumerable.Empty<UnitLegacy>():RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,Math.Max(0,ConfiguredAreaOfEffect))
            .Where(unit=>!unit.Removed&&unit.IsCorpse
                &&Vec2.Dist(Owner.Pos,unit.Pos)<=Math.Max(0,ConfiguredAreaOfEffect))
            .OrderBy(unit=>Vec2.Dist(Owner.Pos,unit.Pos))
            .ThenBy(unit=>unit.SimulationId);
}

public sealed class RuntimeFrostArmorAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeFrostArmorAbility(War3ObjectData objects) { this.objects = objects;  }
    internal War3ObjectData Objects=>objects;
    TargetFlags Targets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive
                :targets;
        }
    }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float ArmorDuration=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float ArmorBonus=>GetLevelFloat("DataB",0,0);
    public float NormalSlowDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroSlowDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalSlowDuration));
    public string BuffRawcode=>TruncateRawcode(GetLevelString("BuffID",0));
    static string TruncateRawcode(string value)=>value.Length>4?value[..4]:value;
    public override bool SupportsAutoCast=>(ObjectData?.GetString("code",Rawcode)??Rawcode)
        .Equals("AUfu",StringComparison.OrdinalIgnoreCase);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>Owner?.World!=null
        &&target?.Alive==true&&!target.Removed&&target.World==Owner.World
        &&target.CanBeTargetedBy(Owner,Targets,useHeroSpellRules:true);
    public bool CanAutoCastOn(UnitLegacy target,bool combatContext=true)=>combatContext
        &&CheckCanUse(target,target?.Pos??default)
        &&Owner.World.SharedSpellsQuery(Owner,target)
        &&(!target.IsIllusion||(Owner.World.GameplayConfig).IllusionsGetAutocast)
        &&!target.Abilities.OfType<RuntimeFrostArmorBuff>().Any()
        &&(ReferenceEquals(target,Owner)||target.MaxLife>0
            &&ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(target.Life,target.MaxLife)>.1f
            &&(ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(target.Life,target.MaxLife)>=.3f
                ||Owner.Mana==Owner.MaxMana))
        // 5e70a0 reserves the combined +3d4 costs of AUfu and AUfn for AI.
        &&(!RuntimeDruidSpellAi.IsComputerEnabled(Owner)||Owner.Mana>=ManaCost
            +(Owner.Abilities.FirstOrDefault(a=>a.Rawcode=="AUfn")?.ManaCost??0));
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        // 3ef390 supplies context=0; AUfu +450 rejects every periodic candidate.
        return false;
    }
    public bool CanReact()=>SupportsAutoCast&&Owner?.World!=null&&!IsRuntimeLocked
        &&(AutoCastActive||RuntimeDruidSpellAi.IsComputerEnabled(Owner))
        &&RuntimeDruidSpellAi.CanInterrupt(Owner);
    public override bool ReceivesPlayerCombatAlarm=>SupportsAutoCast&&AutoCastActive;
    public override void OnEffect(UnitLegacy target,Vec2 point)=>FrostArmorAbilitySystem.OnEffect(this,target,point);

}

public sealed class RuntimeFrostArmorBuff(float armor,float slowDuration,string slowRawcode,
    War3ObjectData objects) : Buff
{
    public override string Name=>ObjectData?.GetString("Bufftip","Frost Armor")??"Frost Armor";
    public override string VisualAttachmentPoint=>"chest";
    public float ArmorValue=>armor;
    public float SlowDuration=>slowDuration;
    public string SlowRawcode=>slowRawcode;
    public War3ObjectData Objects=>objects;
    public void RefreshArmor(float newArmor,float newSlowDuration,string newSlowRawcode,float duration)
    {
        if(newArmor>armor&&Math.Abs(ET.StandalonePathing.Core.NativeSoftFloat.Add(newArmor,-armor))>=.001f)
        {Owner.ArmorBonus+=ET.StandalonePathing.Core.NativeSoftFloat.Add(newArmor,-armor);armor=newArmor;}
        if(newSlowDuration>slowDuration
            &&Math.Abs(ET.StandalonePathing.Core.NativeSoftFloat.Add(newSlowDuration,-slowDuration))>=.001f)slowDuration=newSlowDuration;
        slowRawcode=newSlowRawcode;
        Duration=duration<=0?0:Math.Max(Permanent?0:RemainingSeconds,duration);
        Permanent=duration<=0;RefreshExpiration();
    }
    protected override void OnBuffAdd()=>Owner.ArmorBonus+=armor;
    protected override void OnBuffRemove()=>Owner.ArmorBonus-=armor;
}
