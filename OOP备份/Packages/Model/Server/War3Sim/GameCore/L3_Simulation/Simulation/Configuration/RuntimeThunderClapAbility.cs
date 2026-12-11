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
        // 地面冲击波/凹陷特效(原版每释放一次播一圈地面 ring)。
        world.AddSpecialEffect(
            @"Abilities\Spells\Human\ThunderClap\ThunderClapCaster.mdx",
            Owner.Pos,lifeSpan:1.2f);
        // ★ 地面凹陷: 原版雷霆一击会把施法者周围地面压出一圈浅坑(肉眼可见的地表下沉),
        //   不只是播一个 ring 特效。半径取物编 Area(与伤害判定同一个圆),
        //   触发后由TerrainDeformationTrigger 按模拟时间自动复原。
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
    float _moveSpeedReduction;
    float _attackSpeedReduction;
    public RuntimeThunderClapBuff(
    float moveSpeedReduction,float attackSpeedReduction) { _moveSpeedReduction=moveSpeedReduction; _attackSpeedReduction=attackSpeedReduction; _positive=false; _spellStealable=false; }

    float _appliedMove;
    float _appliedAttack;
    // CBuffThunderClap +334 returns zero; +328 is a no-op transfer.
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Thunder Clap")??"Thunder Clap";

    public void Refresh(float duration,float moveReduction,float attackReduction)
    {
        // CBuffThunderClap +358 = 514840 -> 514320 retains the Buff,
        // extends its timer and replaces both attribute modifiers.
        if(duration>RemainingSeconds)
        {
            Duration=duration;
            RefreshExpiration();
        }
        Owner.SpeedBonus+=_appliedMove;
        Owner.AttackSpeedBonusPct+=_appliedAttack;
        _moveSpeedReduction=moveReduction;_attackSpeedReduction=attackReduction;
        _appliedMove=Owner.MoveSpeedBase*moveReduction;
        _appliedAttack=attackReduction;
        Owner.SpeedBonus-=_appliedMove;
        Owner.AttackSpeedBonusPct-=_appliedAttack;
    }

    protected override void OnBuffAdd()
    {
        _appliedMove=Owner.MoveSpeedBase*_moveSpeedReduction;
        _appliedAttack=_attackSpeedReduction;
        Owner.SpeedBonus-=_appliedMove;
        Owner.AttackSpeedBonusPct-=_appliedAttack;
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_appliedMove;
        Owner.AttackSpeedBonusPct+=_appliedAttack;
        _appliedMove=0;
        _appliedAttack=0;
    }
}
