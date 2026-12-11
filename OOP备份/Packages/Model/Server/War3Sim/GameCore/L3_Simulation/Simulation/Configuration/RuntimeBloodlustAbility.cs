using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Bloodlust（Ablo）：单位目标攻击速度、移动速度和模型缩放 Buff。</summary>


public sealed class RuntimeBloodlustAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    IReadOnlyList<string> _runtimePreloadArts=Array.Empty<string>();
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public override IReadOnlyList<string> RuntimePreloadArts=>_runtimePreloadArts;
    public float AttackSpeedFactor { get; private set; }
    public float MoveSpeedFactor { get; private set; }
    public float ScaleFactor { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string BloodlustBuffRawcode { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshBloodlustData()
    {
        int level=Math.Max(1,Level);
        AttackSpeedFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0);
        MoveSpeedFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0);
        ScaleFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        BloodlustBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(BloodlustBuffRawcode.Length>4)
            BloodlustBuffRawcode=BloodlustBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive
                |TargetFlags.Vulnerable;
        string art=objects?.GetBuff(BloodlustBuffRawcode)?.GetString(
            "TargetArt","");
        _runtimePreloadArts=string.IsNullOrWhiteSpace(art)
            ?Array.Empty<string>():new[]{art.SplitConfig(',', StringSplitOptions.TrimEntries)[0]};
    }

    public override void OnLevelUp()=>RefreshBloodlustData();
    public override void OnLevelDown()=>RefreshBloodlustData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        bool ai=Owner.World.ComputerSpellAi(Owner.PlayerId);
        float range=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(Owner.DefaultAcquisitionRange,
            CastRange,ai,Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        float castRadius=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(CastRange,Owner.CollisionSize);
        float castDistance=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(castRadius,castRadius);
        float bestDistance=0;
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.InCastRange(Owner,range))
        {
            if(!CheckTarget(candidate,candidate.Pos)||Owner.DistanceTo(candidate)>range
                ||candidate.IsIllusion&&!(Owner.World.GameplayConfig).IllusionsGetAutocast
                ||Owner.World.AreAllied(Owner,candidate)&&!Owner.World.SharedSpellsQuery(Owner,candidate)
                ||!candidate.CanAttack||candidate.CurrentTarget() is not { Removed:false } enemy
                // 4be810 tests the caster's relation to the current attack target.
                ||Owner.World.AreAllied(Owner,enemy)||!WorthAutoCastingOn(candidate)
                ||candidate.Abilities.OfType<RuntimeBloodlustBuff>().Any())continue;
            Vec2 candidatePoint=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(candidatePoint.X,candidatePoint.Y));
            bool inside=distance<=castDistance,bestInside=bestDistance<=castDistance;
            if(target!=null&&(inside==bestInside?(inside?distance<bestDistance:distance>=bestDistance):!inside))continue;
            target=candidate;bestDistance=distance;
        }
        point=target?.Pos??default;
        return target!=null&&CheckCanUse(target,point);
    }

    bool WorthAutoCastingOn(UnitLegacy candidate)
    {
        float ratio=candidate.MaxLife==0?0:ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(candidate.Life,candidate.MaxLife);
        // Bloodlust's upper threshold is 0.5 (Ainf uses 0.3).
        return ratio>.1f&&(ratio>=.5f||Owner.Mana==Owner.MaxMana);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
        =>ApplyBuff(objects,this,Owner,target,BloodlustBuffRawcode,AttackSpeedFactor,
            MoveSpeedFactor,ScaleFactor,NormalDuration,HeroDuration);

    internal static void ApplyBuff(War3ObjectData objects,Ability source,UnitLegacy caster,UnitLegacy target,
        string rawcode,float attack,float move,float scale,float normalDuration,float heroDuration)
    {
        if(target?.Alive!=true)return;
        // 49c530 queries native BbLo, independently of authored BuffID.
        var existing=target.GetAbility<RuntimeBloodlustBuff>();
        string boundRawcode=string.IsNullOrEmpty(rawcode)?existing?.Rawcode??"":rawcode;
        var data=objects?.GetBuff(boundRawcode)??existing?.ObjectData??source.ObjectData;
        if(existing!=null)
        {
            float activeDuration=existing.Duration;
            existing.BindBuffObjectData(boundRawcode,data,Math.Max(1,source.Level),caster,source);
            existing.Duration=activeDuration;
            existing.Refresh(attack,move,target.UsesHeroSpellRules?heroDuration:normalDuration);
            return;
        }
        var buff=new RuntimeBloodlustBuff(attack,move,scale);
        buff.BindBuffObjectData(boundRawcode,data,Math.Max(1,source.Level),caster,source);
        buff.Owner=target;buff.ApplyDuration(normalDuration,heroDuration);
        target.AddAbility(buff);
    }
}


public sealed class RuntimeBloodlustBuff(
    float attackSpeedFactor,float moveSpeedFactor,float scaleFactor) : Buff
{
    float _appliedAttack;
    float _appliedMove;
    float _scaleMultiplier=1;

    public override string Name=>
        ObjectData?.GetString("Bufftip","Bloodlust")??"Bloodlust";
    float _attackFactor=attackSpeedFactor,_moveFactor=moveSpeedFactor;
    public float AttackSpeedFactor=>_attackFactor;
    public float MoveSpeedFactor=>_moveFactor;
    public float ScaleFactor=>scaleFactor;

    protected override void OnBuffAdd()
    {
        _appliedAttack=_attackFactor;
        _appliedMove=Owner.MoveSpeedBase*_moveFactor;
        _scaleMultiplier=Math.Max(.01f,1f+scaleFactor);
        Owner.AttackSpeedBonusPct+=_appliedAttack;
        Owner.SpeedBonus+=_appliedMove;
        Owner.VisualScale*=_scaleMultiplier;
    }

    /// <summary>514840 refreshes duration and speed fields; it does not replace scale.</summary>
    public void Refresh(float attack,float move,float duration)
    {
        Owner.AttackSpeedBonusPct-=_appliedAttack;Owner.SpeedBonus-=_appliedMove;
        _attackFactor=attack;_moveFactor=move;
        _appliedAttack=attack;_appliedMove=Owner.MoveSpeedBase*move;
        Owner.AttackSpeedBonusPct+=_appliedAttack;Owner.SpeedBonus+=_appliedMove;
        if(duration<=0)
        {Permanent=true;Duration=0;RefreshExpiration();}
        else if(Permanent||duration>RemainingSeconds)
        {Permanent=false;Duration=duration;RefreshExpiration();}
    }

    protected override void OnBuffRemove()
    {
        Owner.AttackSpeedBonusPct-=_appliedAttack;
        Owner.SpeedBonus-=_appliedMove;
        Owner.VisualScale/=_scaleMultiplier;
        _appliedAttack=0;
        _appliedMove=0;
        _scaleMultiplier=1;
    }
}
