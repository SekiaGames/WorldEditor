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
    string _transformation;
    int? _cargoCost;
    UnitTypeData _movementForm;
    public RuntimePolymorphBuff(string transformation,int? cargoCost=null,UnitTypeData movementForm=null) { _transformation=transformation; _cargoCost=cargoCost; _movementForm=movementForm; _positive=false; }

    public override bool ShowsDurationBar=>true;
    public override bool IsPolymorphEffect=>true;
    public float MinimumMovementSpeed=>_movementForm?.GetFloat("minSpd",0)??0;
    public float MaximumMovementSpeed=>_movementForm?.GetFloat("maxSpd",0)??0;
    public bool CargoCostActive=>_cargoCost.HasValue;
    public int CargoCost=>_cargoCost.GetValueOrDefault();
    string _previousSkin="";
    DefenseType _previousDefense;
    public override string Name=>"Polymorph";
    protected override void OnBuffAdd()
    {
        Owner.Stats.AddMovementSpeedLimits(this);
        if(Owner.Cargo.Entity!=null)UnitCargoHoldOps.RefreshCost(Owner.Cargo.Entity,Owner);
        Owner.AddState(StateModType.Silence);Owner.AddState(StateModType.Disarm);
        _previousSkin=Owner.SkinTypeId;_previousDefense=Owner.DefenseType;
        if(_transformation.Length>0)Owner.SkinTypeId=_transformation;
        Owner.DefenseType=DefenseType.Medium;
    }
    protected override void OnBuffRemove()
    {
        Owner.Stats.RemoveMovementSpeedLimits(this);
        if(Owner.Cargo.Entity!=null)UnitCargoHoldOps.RefreshCost(Owner.Cargo.Entity,Owner);
        Owner.RemoveState(StateModType.Silence);Owner.RemoveState(StateModType.Disarm);
        if(_transformation.Length>0&&Owner.SkinTypeId==_transformation)Owner.SkinTypeId=_previousSkin;
        if(Owner.DefenseType==DefenseType.Medium)Owner.DefenseType=_previousDefense;
    }
}
