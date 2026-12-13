using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Thunder Clap（AHtc）：范围魔法伤害及移动/攻击速度减益。</summary>


public sealed class RuntimeThunderClapAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float Damage { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SlowBuffRawcode { get; private set; }="";

    public void RefreshThunderClapData()
    {
        int level=Math.Max(1,Level);
        Damage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        SlowBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(SlowBuffRawcode.Length>4)SlowBuffRawcode=SlowBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Enemy
                |TargetFlags.Alive|TargetFlags.Vulnerable;
        _allowedTargets=TargetRules.ForEnemyArea(_allowedTargets);
    }

    public override void OnLevelUp()=>RefreshThunderClapData();
    public override void OnLevelDown()=>RefreshThunderClapData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public bool CanAffect(UnitLegacy target)
    {
        if(Owner==null||target?.Alive!=true||target.Removed
            ||!target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
            ||Vec2.Dist(Owner.Pos,target.Pos)>ConfiguredAreaOfEffect)return false;
        // 6547C0 -> +20C=400420 tests the FIRST required hero level,
        // not the learned rank or the number of ranks. Damage immunity is
        // still independently handled by the receiving damage pipeline.
        return NativeSpellTargetRules.Matches(this,target,"AHtc");
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        world.AddSpecialEffect(
            @"Abilities\Spells\Human\ThunderClap\ThunderClapCaster.mdx",
            Owner.Pos,lifeSpan:1.2f);
        float craterRadius=Math.Max(0,ConfiguredAreaOfEffect);
        if(craterRadius>0)
            TerrainDeformationTrigger.Crater(world,Owner.Pos,craterRadius);
        using var query=RuntimeSpatialUnitQuery.RentAround(world,Owner.Pos,ConfiguredAreaOfEffect);
        var candidates=query.Units;int count=0;
        for(int i=0;i<candidates.Count;i++)
        {UnitLegacy candidate=candidates[i];if(CanAffect(candidate))candidates[count++]=candidate;}
        candidates.RemoveRange(count,candidates.Count-count);world.SortUnitsBySimulationId(candidates);
        foreach(UnitLegacy candidate in candidates)
        {
            if(Damage>0)candidate.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=Damage,
                AttackType=AttackType.Spells,
                // CAbilityThunderClap +42C (56D4C0) returns 1<<15.
                DamageType=DamageType.Sonic,
            });
            if(!candidate.Alive)continue;
            bool heroDuration=candidate.UsesHeroSpellRules
                ||candidate.TypeLevel>5&&objects?.Get(candidate.TypeId)?.GetString("race")=="creeps";
            float duration=heroDuration?HeroDuration:NormalDuration;
            // 562000 skips attachment/refresh when the effective duration
            // is zero. It does not remove an existing slow in that case.
            if(duration<=0)continue;
            var existing=candidate.Abilities.OfType<RuntimeThunderClapBuff>()
                .FirstOrDefault(buff=>buff.Rawcode.Equals(SlowBuffRawcode,
                    StringComparison.OrdinalIgnoreCase));
            if(existing!=null)
            {
                existing.Refresh(duration,MoveSpeedReduction,AttackSpeedReduction);
                continue;
            }
            var buff=new RuntimeThunderClapBuff(
                MoveSpeedReduction,AttackSpeedReduction);
            BuffTypeData data=objects?.GetBuff(SlowBuffRawcode);
            if(data!=null)buff.BindBuffObjectData(SlowBuffRawcode,data,
                Math.Max(1,Level),Owner,this);
            else buff.BindObjectData(SlowBuffRawcode,ObjectData,
                Math.Max(1,Level));
            buff.Duration=duration;
            candidate.AddAbility(buff);
        }
    }
}


public sealed class RuntimeThunderClapBuff : Buff
{
    public RuntimeThunderClapBuff(
    float moveSpeedReduction,float attackSpeedReduction)
    {
        InitialMoveSpeedReduction=moveSpeedReduction;
        InitialAttackSpeedReduction=attackSpeedReduction;
        _positive=false;
        _spellStealable=false;
    }

    public float InitialMoveSpeedReduction { get; }
    public float InitialAttackSpeedReduction { get; }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Thunder Clap")??"Thunder Clap";

    public void Refresh(float duration,float moveReduction,float attackReduction)=>
        ThunderClapBuffSystem.Refresh(this,duration,moveReduction,attackReduction);

    protected override void OnBuffAdd()=>ThunderClapBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>ThunderClapBuffSystem.OnBuffRemove(this);

    internal void RefreshThunderClapExpiration()=>RefreshExpiration();
}
