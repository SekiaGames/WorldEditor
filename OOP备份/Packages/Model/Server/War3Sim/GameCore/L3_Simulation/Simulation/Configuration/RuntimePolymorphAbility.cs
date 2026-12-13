using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Aply: unit-target transformation, separate from hero Hex.</summary>


public sealed class RuntimePolymorphAbility(War3ObjectData objects):Ability
{
    TargetFlags _targets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumCreepLevel { get; private set; }
    public float Duration { get; private set; }
    public void RefreshPolymorphData()
    {
        int level=Math.Max(1,Level);
        MaximumCreepLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        _targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _targets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshPolymorphData();
    public override void OnLevelDown()=>RefreshPolymorphData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>Owner?.World!=null
        &&target?.Alive==true&&!target.Removed&&!target.IsHero&&NativeSpellTargetRules.Matches(this,target)
        &&!target.Identity.Is(Classification.Summoned)
        &&!target.State.Is(StateModType.MorphImmune)
        &&target.CanBeTargetedBy(Owner,_targets,useHeroSpellRules:true)
        &&(MaximumCreepLevel==0||objects?.Get(target.TypeId)?.GetString("race")!="creeps"
            ||target.TypeLevel<=MaximumCreepLevel);
    public string TransformationFor(UnitLegacy target)
    {
        string field=target.MovementType switch
        {
            MovementType.Fly=>"DataC",MovementType.Amphibious=>"DataD",
            MovementType.Float=>"DataE",_=>"DataB",
        };
        string[] pool=GetLevelString(field).SplitConfig(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
            .Where(id=>id.Length==4&&objects?.Get(id)!=null).ToArray();
        return pool.Length==0?"":pool[Owner.World.Rng.Next(pool.Length)];
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        foreach(var old in target.Abilities.OfType<RuntimePolymorphBuff>().ToArray())target.RemoveAbility(old);
        string transformation=TransformationFor(target);
        var form=objects?.Get(transformation);
        var buff=new RuntimePolymorphBuff(transformation,form==null?null:form.GetInt("cargosize",0),form);
        string id=BuffRawcodes.FirstOrDefault()??"Bply";
        var data=objects?.GetBuff(id);
        if(data!=null)buff.BindBuffObjectData(id,data,Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(id,ObjectData,Math.Max(1,Level));
        buff.Caster=Owner;buff.SourceAbility=this;buff.ApplyDuration(Duration,Duration);
        target.AddAbility(buff);
    }
}


public sealed class RuntimePolymorphBuff
    :Buff,IMovementSpeedLimits
{
    readonly string initialTransformation;
    readonly int? cargoCost;
    readonly UnitTypeData movementForm;
    public RuntimePolymorphBuff(string transformation,int? cargoCost=null,UnitTypeData movementForm=null) { initialTransformation=transformation; this.cargoCost=cargoCost; this.movementForm=movementForm; _positive=false; }

    public override bool ShowsDurationBar=>true;
    public override bool IsPolymorphEffect=>true;
    public float MinimumMovementSpeed=>movementForm?.GetFloat("minSpd",0)??0;
    public float MaximumMovementSpeed=>movementForm?.GetFloat("maxSpd",0)??0;
    public bool CargoCostActive=>cargoCost.HasValue;
    public int CargoCost=>cargoCost.GetValueOrDefault();
    internal string Transformation=>initialTransformation;
    public override string Name=>"Polymorph";
    protected override void OnBuffAdd()=>PolymorphBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>PolymorphBuffSystem.OnBuffRemove(this);
}
