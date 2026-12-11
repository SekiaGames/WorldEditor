using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeDarkPortalAbility(War3ObjectData objects) : Ability
{
    string[] _unitIds=Array.Empty<string>();
    EntityRef<War3DarkPortalOpening> _opening;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public int MinimumSummonCount { get; private set; }
    public int MaximumSummonCount { get; private set; }
    public float SummonDelay { get; private set; }
    public void RefreshDarkPortalData()
    {
        int level=Math.Max(1,Level);
        _unitIds=RuntimeAbilityNumbers.ReadString(ObjectData,"DataA",level)
            .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Where(id=>id.Length>=4).Select(id=>id[..4]).ToArray();
        MinimumSummonCount=Math.Max(0,
            RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,0));
        MaximumSummonCount=Math.Max(MinimumSummonCount,
            RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,
                MinimumSummonCount));
        SummonDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
    }
    public override void OnLevelUp()=>RefreshDarkPortalData();
    public override void OnLevelDown()=>RefreshDarkPortalData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        // 4ace90 saves XY and arms the ability-owned +164 timer. Recasting
        // replaces that timer; ending the cast does not end the opening.
        War3DarkPortalOpeningOps.Cancel(_opening.Entity);
        _opening=War3DarkPortalOpeningOps.Begin(Owner.World,this,point,SummonDelay);
    }
    public override void OnRemove()
    {
        War3DarkPortalOpeningOps.Cancel(_opening.Entity);
        base.OnRemove();
    }
    internal void DeliverSummons(World world,Vec2 point)
    {
        if(Owner?.World!=world||Owner.Removed||_unitIds.Length==0)return;
        int count=MinimumSummonCount==MaximumSummonCount?MinimumSummonCount
            :Owner.World.Rng.Next(MinimumSummonCount,MaximumSummonCount+1);
        // 4bb710 reads the current level, pool and source player at delivery.
        // Its player/facing values then remain fixed throughout this batch.
        string[] units=_unitIds;int player=Owner.PlayerId,team=Owner.Team;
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
    string _infernoAbilityId="";
    RuntimeInfernoAbility _inferno;
    EntityRef<War3RainOfChaos> _activeRain;
    double _endAt;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public override float ExpectedChannelDuration=>ChannelDuration;
    public float ChannelDuration { get; private set; }
    public int InfernalCount { get; private set; }
    public float ImpactInterval { get; private set; }
    /// <summary>★ D-16: 物编 EfctID(RainOfChaos=XErc) 指定的落点爆炸美术候选路径。</summary>
    public IReadOnlyList<string> ImpactEffectArts { get; private set; }=Array.Empty<string>();
    public void RefreshRainOfChaosData()
    {
        int level=Math.Max(1,Level);
        _infernoAbilityId=RuntimeAbilityNumbers.ReadString(ObjectData,"DataA",level);
        if(_infernoAbilityId.Length>4)_infernoAbilityId=_infernoAbilityId[..4];
        InfernalCount=Math.Max(0,RuntimeAbilityNumbers.ConvertFloatMiniToInt(
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,1)));
        ImpactInterval=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        // 4d29f0 stores trunc(DataB) * Dur + .01 in the channel duration.
        ChannelDuration=ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(InfernalCount,ImpactInterval),.01f);
        // ★ D-16: 原版每颗地狱火落点要播 EfctID 指定的爆炸美术(XErc)。
        //   旧实现直接传基类 `EffectArts`, 而 1.27 的 AbilityBuffData.slk 里
        //   **没有任何模型路径列** -> EffectArts 恒为空 -> 落点视觉全靠
        //   inferno 自身美术。这里显式按 EfctID 走公共解析器拿候选路径。
        ImpactEffectArts=War3EffectArtResolver.Candidates(
            ReadEffectRawcode(ObjectData,level));
        // 物编显式配置的 EffectArt 优先(自定义地图可能直接配了路径)。
        if(ImpactEffectArts.Count==0&&EffectArts.Count>0)
            ImpactEffectArts=EffectArts;
        AbilityTypeData infernoData=objects?.GetAbility(_infernoAbilityId);
        if(infernoData==null)
        {
            _inferno=null;
            return;
        }
        _inferno=new RuntimeInfernoAbility(objects);
        _inferno.BindObjectData(_infernoAbilityId,infernoData,
            Math.Clamp(level,1,Math.Max(1,RuntimeAbilityNumbers.ReadInt(
                infernoData,"levels",1,1))),false);
        _inferno.RefreshInfernoData();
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
    public override void OnLevelUp()=>RefreshRainOfChaosData();
    public override void OnLevelDown()=>RefreshRainOfChaosData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(_inferno==null||InfernalCount<=0||Owner?.World==null)return;
        ClearRain();
        _activeRain=War3RainOfChaosOps.Begin(Owner.World,this,Owner,
            point,Math.Max(0,ConfiguredAreaOfEffect),InfernalCount,ImpactInterval,
            ImpactEffectArts);
        _endAt=Owner.World.Tick*(double)World.TickSeconds+ChannelDuration;
        if(IsCasting)Owner.Flags|=UnitFlags.Channeling;
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        if(Owner.World.Tick*(double)World.TickSeconds+.000001>=_endAt)FinishChannel(false);
    }
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    void ClearRain()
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
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int SummonCount { get; private set; }
    public float SummonedUnitDuration { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";
    public string BuffRawcode { get; private set; }="";

    public void RefreshVengeanceData()
    {
        int level=Math.Max(1,Level);
        SummonCount=Math.Max(0,
            RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,1));
        SummonedUnitDuration=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        SummonedUnitRawcode=NormalizeRawcode(
            RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",level));
        BuffRawcode=NormalizeRawcode(
            RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level));
    }

    public override void OnLevelUp()=>RefreshVengeanceData();
    public override void OnLevelDown()=>RefreshVengeanceData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(SummonCount<=0||Owner?.World==null)return;
        float radius=Math.Max(64,ConfiguredAreaOfEffect);
        for(int index=0;index<SummonCount;index++)
        {
            float angle=Owner.Facing+(index-(SummonCount-1)*.5f)*.55f;
            Vec2 spawn=Owner.Pos+new Vec2(MathF.Cos(angle),MathF.Sin(angle))*radius;
            RuntimeAbilityFactory.SpawnSummoned(objects,Owner,SummonedUnitRawcode,spawn,SummonedUnitDuration,string.IsNullOrWhiteSpace(BuffRawcode)?"BTLF":BuffRawcode,null,null,true,false,null,null,null);
        }
    }

    static string NormalizeRawcode(string value)=>string.IsNullOrWhiteSpace(value)
        ||value=="-"?"":value.Length>4?value[..4]:value;
}


/// <summary>CAbilityVengeance（Avng）：每具尸体生成两组召唤物，按来源限制魂数。</summary>

public sealed class RuntimeSpiritOfVengeanceAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool SupportsAutoCast=>true;
    public int SummonCount { get; private set; }
    public int SecondarySummonCount { get; private set; }
    public int MaximumSpirits { get; private set; }
    public bool KillOnSourceDeath { get; private set; }
    public float SummonedUnitDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";
    public string SecondaryUnitRawcode { get; private set; }="";
    public string BuffRawcode { get; private set; }="";
    public int ActiveSpiritCount=>OwnedSpirits().Count();
    public void RefreshSpiritOfVengeanceData()
    {
        int level=Math.Max(1,Level);
        SummonCount=Math.Max(0,ReadCount("DataA",level));
        SecondarySummonCount=Math.Max(0,ReadCount("DataB",level));
        MaximumSpirits=ReadCount("DataE",level);
        KillOnSourceDeath=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataF",level,0)!=0;
        SummonedUnitDuration=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,SummonedUnitDuration));
        // Avng 的产物 rawcode 位于 DataC；AEsv 的第一层产物才使用 UnitID。
        SummonedUnitRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"DataC",level);
        if(SummonedUnitRawcode.Length>4)SummonedUnitRawcode=SummonedUnitRawcode[..4];
        SecondaryUnitRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"DataD",level);
        if(SecondaryUnitRawcode.Length>4)SecondaryUnitRawcode=SecondaryUnitRawcode[..4];
        BuffRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level);
        if(BuffRawcode.Length>4)BuffRawcode=BuffRawcode[..4];
    }
    int ReadCount(string field,int level)=>RuntimeAbilityNumbers.ConvertFloatMiniToInt(
        RuntimeAbilityNumbers.ReadFloat(ObjectData,field,level,0));
    public override void OnLevelUp()=>RefreshSpiritOfVengeanceData();
    public override void OnLevelDown()=>RefreshSpiritOfVengeanceData();
    // Inherited +478=527150: admit the whole batch; do not partially fill a cap.
    bool HasCapacity=>ActiveSpiritCount+SummonCount+SecondarySummonCount<=MaximumSpirits;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&Owner?.World!=null&&HasCapacity&&EligibleCorpses().Any();
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;
        point=Owner?.Pos??default;
        return AutoCastActive&&Owner?.Alive==true&&CheckCanUse(null,point);
    }
    public int CountEligibleCorpses()=>EligibleCorpses().Count();
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null)return;
        UnitLegacy corpse=EligibleCorpses().FirstOrDefault();if(corpse==null)return;
        float duration=corpse.UsesHeroSpellRules?HeroDuration:SummonedUnitDuration;
        SpawnGroup(SummonedUnitRawcode,SummonCount,corpse.Pos,duration);
        SpawnGroup(SecondaryUnitRawcode,SecondarySummonCount,corpse.Pos,duration);
        // 530cb0 retires one corpse after both groups, even if creation failed.
        Owner.World.RemoveUnitSilent(corpse);
    }
    void SpawnGroup(string id,int count,Vec2 position,float duration)
    {
        if(id.Length<4||objects?.Get(id[..4])==null)return;
        for(int i=0;i<count;i++)
            RuntimeAbilityFactory.SpawnSummoned(objects,Owner,id,position,0,null,null,unit=>
            {
                string rawcode=string.IsNullOrWhiteSpace(BuffRawcode)?"Bvng":BuffRawcode;
                War3UnitBridge.ApplyTimedLife(unit,rawcode,duration,
                    Owner?.SimulationId??0);
                var marker=new AbilityDisplayBuff(false,magic:false,
                    timedLife:true,stealable:false);
                var data=objects?.GetBuff(rawcode);
                if(data!=null)marker.BindBuffObjectData(rawcode,data,Math.Max(1,Level),Owner,this);
                else marker.BindObjectData(rawcode,ObjectData,Math.Max(1,Level));
                marker.Duration=duration;marker.Permanent=duration<=0;unit.AddAbility(marker);
            },true,false,null,null,null);
    }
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
    IEnumerable<UnitLegacy> EligibleCorpses()=>Owner?.World==null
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
    TargetFlags _targets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float ArmorDuration { get; private set; }
    public float ArmorBonus { get; private set; }
    public float NormalSlowDuration { get; private set; }
    public float HeroSlowDuration { get; private set; }
    public string BuffRawcode { get; private set; }="";
    public override bool SupportsAutoCast=>(ObjectData?.GetString("code",Rawcode)??Rawcode)
        .Equals("AUfu",StringComparison.OrdinalIgnoreCase);
    public void RefreshFrostArmorData()
    {
        int level=Math.Max(1,Level);
        ArmorDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        ArmorBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        NormalSlowDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroSlowDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalSlowDuration));
        BuffRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level);
        if(BuffRawcode.Length>4)BuffRawcode=BuffRawcode[..4];
        _targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_targets==TargetFlags.None)_targets=TargetFlags.Ground|TargetFlags.Air
            |TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive;
    }
    public override void OnLevelUp()=>RefreshFrostArmorData();
    public override void OnLevelDown()=>RefreshFrostArmorData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>Owner?.World!=null
        &&target?.Alive==true&&!target.Removed&&target.World==Owner.World
        &&target.CanBeTargetedBy(Owner,_targets,useHeroSpellRules:true);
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
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        float slowDuration=target.UsesHeroSpellRules?HeroSlowDuration:NormalSlowDuration;
        string slowRawcode=BuffRawcodes.ElementAtOrDefault(1)??"Bfro";
        var buff=target.GetAbility<RuntimeFrostArmorBuff>();
        bool fresh=buff==null;
        if(fresh)buff=new RuntimeFrostArmorBuff(ArmorBonus,slowDuration,slowRawcode,objects);
        BuffTypeData data=objects?.GetBuff(BuffRawcode);
        if(data!=null)buff.BindBuffObjectData(BuffRawcode,data,Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(BuffRawcode,ObjectData,Math.Max(1,Level));
        if(fresh){buff.Duration=ArmorDuration;buff.Permanent=ArmorDuration<=0;target.AddAbility(buff);}




































        else buff.RefreshArmor(ArmorBonus,slowDuration,slowRawcode,ArmorDuration);
    }
}


public sealed class RuntimeFrostArmorBuff(float armor,float slowDuration,string slowRawcode,
    War3ObjectData objects) : Buff
{
    public override string Name=>ObjectData?.GetString("Bufftip","Frost Armor")??"Frost Armor";
    // 冰甲应包裹身体, 修正挂点(原版 Targetattach 取 chest/body, 不应在头后)。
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
