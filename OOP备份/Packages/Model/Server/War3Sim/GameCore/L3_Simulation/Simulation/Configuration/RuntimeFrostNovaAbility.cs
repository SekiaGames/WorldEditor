﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Frost Nova（AUfn）：主目标伤害叠加范围伤害并刷新冰霜减速 Buff。</summary>


public sealed class RuntimeFrostNovaAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeFrostNovaAbility(War3ObjectData objects) { this.objects = objects;  }
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float AreaDamage { get; private set; }
    public float TargetDamage { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;
    public int NextComputerReactionTick;

    public void RefreshFrostNovaData()
    {
        int level=Math.Max(1,Level);
        AreaDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        TargetDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Organic
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshFrostNovaData();
    public override void OnLevelDown()=>RefreshFrostNovaData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        Owner?.World!=null&&target?.Alive==true&&!target.Removed
        &&target.World==Owner.World&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null||target?.Alive!=true)return;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        // 56DA80 -> 56A7F0 adapts the area relation independently of the
        // primary target. Neutral area recipients are enabled for a neutral primary.
        TargetFlags areaTargets=TargetRules.ForEnemyArea(_allowedTargets,
            TargetRules.RelationOf(Owner,target)==TargetFlags.Neutral);
        UnitLegacy[] victims=RuntimeSpatialUnitQuery.Around(world,target.Pos,radius).Where(unit=>unit.Alive&&!unit.Removed
                &&unit.CanBeTargetedBy(Owner,areaTargets,useHeroSpellRules:true)
                &&(ReferenceEquals(unit,target)
                    ||(radius>0&&Vec2.Dist(target.Pos,unit.Pos)<=radius)))
            .OrderBy(unit=>ReferenceEquals(unit,target)?0:1)
            .ThenBy(unit=>Vec2.Dist(target.Pos,unit.Pos))
            .ThenBy(unit=>unit.SimulationId)
            .ToArray();
        foreach(UnitLegacy victim in victims)
        {
            // 573b10 delivers DataA before checking whether frost can attach.
            victim.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=AreaDamage,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Magic,
            });
            if(victim.Alive&&!victim.Removed&&!victim.MagicImmune&&!victim.Invulnerable)ApplyFrost(victim);
        }
        // 56da80 completes the entire area callback before delivering DataB
        // to the original target. Damage/buff reactions can observe both stages.
        if(target.Alive&&!target.Removed)target.TakeDamage(new DamageData
        {
            Source=Owner,Amount=TargetDamage,AttackType=AttackType.Spells,DamageType=DamageType.Magic
        });
    }

    void ApplyFrost(UnitLegacy target)
    {
        string rawcode=BuffRawcodes.FirstOrDefault()??"";
        War3GameplayConfig gameplay=Owner?.World?.GameplayConfig
            ??War3GameplayConfig.Default;
        float duration=target.UsesHeroSpellRules?HeroDuration:NormalDuration;
        var retained=target.GetAbility<RuntimeFrostNovaBuff>();
        if(retained!=null)
        {
            // 561b30 -> CBuffFrost+360=4ca040 -> 514840 retains the object.
            // Source/modifiers refresh even when its longer timer is kept.
            retained.RefreshFrom(this,rawcode,objects?.GetBuff(rawcode),duration,
                gameplay.FrostMoveSpeedDecrease,gameplay.FrostAttackSpeedDecrease);
            return;
        }
        foreach(Buff existing in target.Abilities.OfType<Buff>()
                    .Where(buff=>buff is RuntimeFrostNovaBuff||rawcode.Length>0&&buff.Rawcode==rawcode).ToArray())
            target.RemoveAbility(existing);
        var buff=new RuntimeFrostNovaBuff(gameplay.FrostMoveSpeedDecrease,
            gameplay.FrostAttackSpeedDecrease);
        BuffTypeData data=objects?.GetBuff(rawcode);
        if(data!=null)buff.BindBuffObjectData(rawcode,data,Math.Max(1,Level),
            Owner,this);
        else buff.BindObjectData(rawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=duration;
        buff.Permanent=buff.Duration<=0;
        target.AddAbility(buff);
    }
}


public sealed class RuntimeFrostNovaBuff(
    float moveSpeedReduction,float attackSpeedReduction) : Buff
{
    float _appliedMove;
    float _appliedAttack;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Frost Nova")??"Frost Nova";

    public void RefreshFrom(RuntimeFrostNovaAbility source,string rawcode,IRuntimeObjectData data,
        float duration,float move,float attack)
    {
        float remaining=Permanent?0:RemainingSeconds;
        // 515320 retains identity when the incoming descriptor rawcode is zero.
        bool keepIdentity=string.IsNullOrEmpty(rawcode);
        BindBuffObjectData(keepIdentity?Rawcode:rawcode,keepIdentity?ObjectData:data,
            Math.Max(1,source.Level),source.Owner,source);
        Duration=duration<=0?0:Math.Max(remaining,duration);
        Permanent=duration<=0;
        RefreshExpiration();
        moveSpeedReduction=move;attackSpeedReduction=attack;
        ApplyModifiers();
    }

    protected override void OnBuffAdd()=>ApplyModifiers();
    void ApplyModifiers()
    {
        float move=Owner.MoveSpeedBase*Math.Clamp(moveSpeedReduction,0,1);
        float attack=Math.Clamp(attackSpeedReduction,0,1);
        Owner.AttackSpeedBonusPct+=_appliedAttack-attack;
        Owner.SpeedBonus+=_appliedMove-move;
        _appliedMove=move;_appliedAttack=attack;
    }

    protected override void OnBuffRemove()
    {
        Owner.AttackSpeedBonusPct+=_appliedAttack;
        Owner.SpeedBonus+=_appliedMove;
        _appliedMove=0;
        _appliedAttack=0;
    }
}
