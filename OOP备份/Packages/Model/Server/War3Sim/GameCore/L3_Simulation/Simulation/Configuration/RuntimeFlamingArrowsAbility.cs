using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityFlamingArrows（AHfa）：手动单发或自动攻击，在发射时扣蓝并保留附伤。</summary>


public sealed class RuntimeFlamingArrowsAbility : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float BonusDamage { get; private set; }
    public float DataB { get; private set; }
    public float DataC { get; private set; }

    public void RefreshFlamingArrowsData()
    {
        int level=Math.Max(1,Level);
        BonusDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        DataB=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        DataC=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
    }

    public override void OnLevelUp()=>RefreshFlamingArrowsData();
    public override void OnLevelDown()=>RefreshFlamingArrowsData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target?.Alive==true&&!target.Removed&&Owner!=null
            &&!(Owner.World?.AreAllied(Owner,target)??target.Team==Owner.Team);

    // Temporary attack-command bridge; one-shot request state belongs to the
    // ability. Native +424 submits a weapon request, not an order subclass.
    COrderTarget _manualCommand;
    public int AttackEffectPriority=>_manualCommand!=null&&ReferenceEquals(Owner?.Current,_manualCommand)?0xb:0x18;
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int orderId)
    {
        if(!CheckTarget(target,point)||!CheckConfiguredTarget(target))return null;
        return _manualCommand=new COrderTarget(target)
            {JassOrderId=orderId,EventTargetKind=EventTargetKind.UnitLegacy};
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!ReferenceEquals(Owner?.Current,_manualCommand))_manualCommand=null;
    }
    public override void OnRemove()=>_manualCommand=null;

    public void PrepareAttack(UnitLegacy target)
    {
        bool requested=_manualCommand!=null&&ReferenceEquals(Owner?.Current,_manualCommand)
            &&ReferenceEquals(_manualCommand.Target,target);
        if((!requested&&!AutoCastActive)||Level<=0||IsDisabled||IsTechTreeLocked
            ||!CheckTarget(target,target?.Pos??default)||!CheckConfiguredTarget(target)
            ||Owner.Mana<RequiredMana)return;
        Owner.Mana-=ManaCost;
        if(requested)_manualCommand=null;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.FlamingArrows=true;
        execution.FlamingBonus=BonusDamage;
        execution.FlamingArt=MissileArt;
        return;
    }

    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData damage)
    {
        // Direct damage callers may still request this hook; weapon attacks use
        // IAttackLaunchModifier and deliberately skip it at impact.
        if(damage.IsAttack)PrepareAttack(target);
    }

    public float RequiredMana
    {
        get
        {
            Ability starfall=Owner?.GetAbility("AEsf");
            return ManaCost+(starfall is {Level:>0}?starfall.ManaCost:0);
        }
    }
}
