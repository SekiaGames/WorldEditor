using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Drunken Haze（ANdh）：目标区域内单位获得未命中率和移动减速。</summary>


public sealed class RuntimeDrunkenHazeAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.UnitOrPoint;
    public float FireDamageIncrease { get; private set; }
    public float MissChance { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string HazeBuffRawcode { get; private set; }="";

    public void RefreshDrunkenHazeData()
    {
        int level=Math.Max(1,Level);
        FireDamageIncrease=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0);
        MissChance=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0),0,1);
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        HazeBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(HazeBuffRawcode.Length>4)HazeBuffRawcode=HazeBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshDrunkenHazeData();
    public override void OnLevelDown()=>RefreshDrunkenHazeData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target==null||target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        float miss=MissChance,move=MoveSpeedReduction,extra=FireDamageIncrease;
        float normal=NormalDuration,hero=HeroDuration;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        string rawcode=HazeBuffRawcode;
        int level=Math.Max(1,Level);
        IRuntimeObjectData abilityData=ObjectData;
        TargetFlags targets=_allowedTargets;
        Vec2 launchPoint=target?.Pos??point;
        bool homing=MissileHoming;
        if(MissileSpeed>0)
        {
            if(target!=null)War3AbilityMissileOps.Create(world, Owner,target,
                MissileArt,MissileSpeed,MissileArc,(w,hit)=>ApplyHaze(w,homing?hit.Pos:launchPoint,hit,
                    miss,move,extra,normal,hero,radius,rawcode,level,abilityData,targets));
            else War3AbilityMissileOps.Create(world, Owner,point,
                MissileArt,MissileSpeed,MissileArc,w=>ApplyHaze(w,point,null,
                    miss,move,extra,normal,hero,radius,rawcode,level,abilityData,targets));
        }
        else ApplyHaze(world,launchPoint,target,miss,move,extra,normal,hero,radius,rawcode,level,abilityData,targets);
    }
    void ApplyHaze(World world,Vec2 center,UnitLegacy primary,
        float miss,float move,float extra,float normalDuration,float heroDuration,float radius,
        string rawcode,int level,IRuntimeObjectData abilityData,TargetFlags targets)
    {
        IEnumerable<UnitLegacy> area=radius<=0&&primary!=null?new[]{primary}
            :RuntimeSpatialUnitQuery.Around(world,center,radius);
        var candidates=area.Where(unit=>unit.Alive&&!unit.Removed
            &&unit.CanBeTargetedBy(Owner,targets,useHeroSpellRules:true)
            &&Vec2.Dist(center,unit.Pos)<=radius)
            .OrderBy(unit=>unit.SimulationId);
        foreach(UnitLegacy candidate in candidates.ToArray())
        {
            foreach(RuntimeDrunkenHazeBuff existing in candidate.Abilities
                    .OfType<RuntimeDrunkenHazeBuff>()
                    .Where(buff=>buff.Rawcode.Equals(rawcode,StringComparison.OrdinalIgnoreCase)).ToArray())
                candidate.RemoveAbility(existing);
            UnitLegacy caster=Owner.Removed?null:Owner;
            var buff=new RuntimeDrunkenHazeBuff(miss,move,extra)
            {Caster=caster,SourceAbility=this};
            BuffTypeData data=objects?.GetBuff(rawcode);
            if(data!=null)buff.BindBuffObjectData(rawcode,data,level,caster,this);
            else buff.BindObjectData(rawcode,abilityData,level);
            buff.Duration=candidate.UsesHeroSpellRules?heroDuration:normalDuration;
            candidate.AddAbility(buff);
        }
    }

}

public sealed class RuntimeDrunkenHazeBuff(
    float missChance,float moveSpeedReduction,float fireDamageIncrease) : Buff
{
    float _appliedMove;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Drunken Haze")??"Drunken Haze";
    public float MissChance=>missChance;
    public float FireDamageIncrease=>fireDamageIncrease;

    protected override void OnBuffAdd()
    {
        _appliedMove=Owner.MoveSpeedBase*moveSpeedReduction;
        Owner.SpeedBonus-=_appliedMove;
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_appliedMove;
        _appliedMove=0;
    }
    public void ApplyOutgoingDamage(ref DamageData d)
    {
        if(d.IsAttack&&!d.CannotMiss&&Owner.World.Rng.NextSingle()<missChance)
            d.DamageMultiplier=0;
    }
}
