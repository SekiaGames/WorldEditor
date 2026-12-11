using System;
namespace ET.OpenWC3.Game;

/// <summary>Charm（ANch）：校验 DataA 单位等级上限并永久转移所有权。</summary>


public sealed class RuntimeCharmAbility : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumCreepLevel { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshCharmData()
    {
        int level=Math.Max(1,Level);
        MaximumCreepLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.NonHero
                |TargetFlags.Organic|TargetFlags.Alive|TargetFlags.Vulnerable;
        else
        {
            if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
                _allowedTargets|=TargetFlags.Alive;
            if((_allowedTargets&(TargetFlags.Vulnerable
                    |TargetFlags.Invulnerable))==0)
                _allowedTargets|=TargetFlags.Vulnerable;
        }
    }

    public override void OnLevelUp()=>RefreshCharmData();
    public override void OnLevelDown()=>RefreshCharmData();

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true
        &&target.TypeLevel<=MaximumCreepLevel
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target==null||Owner==null)return;
        // 4ac600 checks the live illusion bit before querying the caster's
        // player. Illusions take CUnit +124=67b310 (zero life), not 49fb30's
        // ownership path, and do not attribute damage to the caster.
        if(target.IsIllusion)
        {
            target.Death.QueueZeroLife019F();
            return;
        }
        int previousOwner=target.PlayerId;
        target.PlayerId=Owner.PlayerId;
        target.Team=Owner.Team;
        // Identity's ownership boundary refreshes alliance vision and preserves
        // this unit's own UnitShareVision grants; never copy the caster's grants.
        target.TeamColorIndex=target.TypeTeamColorIndex>=0
            ?target.TypeTeamColorIndex:Owner.TeamColorIndex;
        target.HasCustomTeamColor=false;
        target.ForceIssue(new COrder(851972));
        EventBus.Fire(target.World, new EventContext
        {
            Event=GameEvent.UnitChangedOwner,
            Source=target,
            Target=target,
            TriggerUnit=target,
            TriggerPlayerId=previousOwner,
            PreviousOwnerId=previousOwner,
        });
    }
}
