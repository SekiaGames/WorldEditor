using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityFeedback（Afbk）：命中时抽取目标魔法并按抽取量附加伤害。</summary>


public sealed class RuntimeFeedbackAbility : Ability
{
    public int AttackEffectPriority=>0x18; // 586fb0 / 586bd0.
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float MaximumManaDrained=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float DamageRatio=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float MaximumHeroManaDrained=>Math.Max(0,GetLevelFloat("DataC",0,MaximumManaDrained));
    public float HeroDamageRatio=>Math.Max(0,GetLevelFloat("DataD",0,DamageRatio));
    public float SummonedDamage=>Math.Max(0,GetLevelFloat("DataE",0,0));
    public float LastManaDrained { get; private set; }
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if(targets==TargetFlags.None)
                targets=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy;
            return targets;
        }
    }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    bool Eligible(UnitLegacy source,UnitLegacy target)=>Level>0&&!IsDisabled&&!IsRuntimeLocked
        &&source!=null&&!source.IsIllusion&&target?.Alive==true&&!target.Removed&&!target.MagicImmune
        &&(source.World?.AreEnemies(source,target)??target.Team!=source.Team)
        &&target.CanBeTargetedBy(source,AllowedTargets,useHeroSpellRules:true);
    public void PrepareAttack(UnitLegacy target)
    {
        if(!Eligible(Owner,target))return;
        bool special=(target.Is(Classification.Summoned)||target.IsIllusion)&&SummonedDamage>0;
        if(target.Mana<=0&&!special)return; // 586bd0 rejects no-mana ordinary targets.
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.Feedback=true;
        execution.FeedbackMaximum=MaximumManaDrained;
        execution.FeedbackRatio=DamageRatio;
        execution.FeedbackHeroMaximum=MaximumHeroManaDrained;
        execution.FeedbackHeroRatio=HeroDamageRatio;
        execution.FeedbackSummoned=SummonedDamage;
        execution.FeedbackAbility=this;
        return;
    }

    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData damage)
    {
        if(!Eligible(Owner,target)){LastManaDrained=0;return;}
        ApplyFeedback(Owner,target,ref damage,MaximumManaDrained,DamageRatio,
            MaximumHeroManaDrained,HeroDamageRatio,SummonedDamage);
    }
    public void ApplyFeedback(UnitLegacy source,UnitLegacy target,ref DamageData damage,float maximumMana,float damageRatio,
        float maximumHeroMana,float heroDamageRatio,float summonedDamage)
    {
        LastManaDrained=0;
        if(!damage.IsAttack||source==null||source.IsIllusion||target?.Alive!=true
            ||target.Removed||target.MagicImmune
            ||!(source.World?.AreEnemies(source,target)??target.Team!=source.Team)
            ||!target.CanBeTargetedBy(source,AllowedTargets,useHeroSpellRules:true))return;
        bool specialDamage=(target.Identity.Is(Classification.Summoned)||target.IsIllusion)
            &&summonedDamage>0;
        if(specialDamage)
        {
            damage.BonusAmount+=summonedDamage;
        }
        float maximum=target.IsHero?maximumHeroMana:maximumMana;
        float ratio=target.IsHero?heroDamageRatio:damageRatio;
        LastManaDrained=Math.Min(Math.Max(0,target.Mana),maximum);
        if(LastManaDrained<=0)
        {
            if(specialDamage)SpawnAttackArt(target);
            return;
        }
        target.Mana-=LastManaDrained;
        damage.BonusAmount+=LastManaDrained*ratio;
        SpawnAttackArt(target);
    }

    void SpawnAttackArt(UnitLegacy target)
    {
        if(Owner?.World==null)return;
        foreach(string art in SpecialArts)
            SpawnAttachedArt(art,target,SpecialAttachments,1.2f);
    }
}
