using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityColdArrows（AHca/ANfa）：武器单发/自动箭，发射时保存费用与减速参数。</summary>


public sealed class RuntimeColdArrowsAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    COrderTarget _manualCommand;
    public int AttackEffectPriority=>_manualCommand!=null&&ReferenceEquals(Owner?.Current,_manualCommand)?0xb:0x18;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float BonusDamage { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public int StackingType { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SlowBuffRawcode { get; private set; }="";

    public void RefreshColdArrowsData()
    {
        int level=Math.Max(1,Level);
        BonusDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        StackingType=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataD",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        var buffs=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level)
            .SplitConfig(',',StringSplitOptions.TrimEntries
                |StringSplitOptions.RemoveEmptyEntries);
        SlowBuffRawcode=buffs.Length>1?buffs[1]:buffs.FirstOrDefault()??"";
        if(SlowBuffRawcode.Length>4)SlowBuffRawcode=SlowBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshColdArrowsData();
    public override void OnLevelDown()=>RefreshColdArrowsData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target?.Alive==true&&!target.Removed&&Owner!=null
            &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int orderId)
    {
        // +424=4eded0 requests one shot from the ordinary weapon module.
        if(!CheckTarget(target,point)||!Owner.SelectWeapon(target).Present)return null;
        return _manualCommand=new COrderTarget(target)
            {JassOrderId=orderId,EventTargetKind=EventTargetKind.UnitLegacy};
    }
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!ReferenceEquals(Owner?.Current,_manualCommand))_manualCommand=null;
    }
    public override void OnRemove()=>_manualCommand=null;
    public override void OnDeath(){_manualCommand=null;base.OnDeath();}
    public void PrepareAttack(UnitLegacy target)
    {
        bool requested=_manualCommand!=null&&ReferenceEquals(Owner?.Current,_manualCommand)
            &&ReferenceEquals(_manualCommand.Target,target);
        if((!requested&&!AutoCastActive)||Level<1||IsDisabled||IsRuntimeLocked||CdRemaining>0
            ||!CheckTarget(target,target?.Pos??default)||Owner.Mana<ManaCost)return;
        Owner.Mana-=ManaCost;
        if(requested)_manualCommand=null;
        // 4b0000 prepares each missile's slow and duration before dispatch.
        // An illusion keeps the arrow selection but contributes zero slow.
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.ColdArrows=true;
        execution.ColdBonus=BonusDamage;
        execution.ColdMove=Owner.IsIllusion?0:MoveSpeedReduction;
        execution.ColdAttack=Owner.IsIllusion?0:AttackSpeedReduction;
        execution.ColdDuration=target.UsesHeroSpellRules?HeroDuration:NormalDuration;
        execution.ColdLevel=Math.Max(1,Level);
        execution.ColdRawcode=SlowBuffRawcode;
        execution.ColdAbility=this;
        return;
    }
    public void ApplySlowHit(UnitLegacy target,float move,float attack,float duration,int level,string rawcode)
    {
        foreach(RuntimeColdArrowsBuff old in target.Abilities
                    .OfType<RuntimeColdArrowsBuff>()
                    .Where(buff=>buff.Rawcode.Equals(rawcode,
                        StringComparison.OrdinalIgnoreCase)).ToArray())
            target.RemoveAbility(old);
        var buff=new RuntimeColdArrowsBuff(move,attack);
        BuffTypeData data=objects?.GetBuff(rawcode);
        if(data!=null)buff.BindBuffObjectData(rawcode,data,level,Owner,this);
        else buff.BindObjectData(rawcode,ObjectData,level);
        buff.ApplyDuration(duration,duration);
        target.AddAbility(buff);
    }
}


public sealed class RuntimeColdArrowsBuff : Buff
{
    float _moveSpeedReduction;
    float _attackSpeedReduction;
    public RuntimeColdArrowsBuff(
    float moveSpeedReduction,float attackSpeedReduction) { _moveSpeedReduction=moveSpeedReduction; _attackSpeedReduction=attackSpeedReduction; _positive=false; }

    float _appliedMove;
    float _appliedAttack;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Cold Arrows")??"Cold Arrows";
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
