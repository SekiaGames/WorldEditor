using System;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeBlackArrowAbility(War3ObjectData objects) : Ability
{
    COrderTarget _manualCommand;
    public int AttackEffectPriority=>_manualCommand!=null&&ReferenceEquals(Owner?.Current,_manualCommand)?0xb:0x18;
    TargetFlags _allowedTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float BonusDamage { get; private set; }
    public int SummonedUnitCount { get; private set; }
    public float SummonedUnitDuration { get; private set; }
    public float MarkDuration { get; private set; }
    public void RefreshBlackArrowData()
    {
        int level=Math.Max(1,Level);
        BonusDamage=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        SummonedUnitCount=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataB",level,1));
        SummonedUnitDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0));
        MarkDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshBlackArrowData();
    public override void OnLevelDown()=>RefreshBlackArrowData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true
        &&!target.Removed&&Owner!=null&&target.CanBeTargetedBy(Owner,_allowedTargets);

    // Native +424=4eded0 submits a one-shot request to the ordinary weapon
    // module. Keep the request scoped to its attack command, as for AHfa.
    public COrder CreateBehavior(UnitLegacy target,Vec2 point,int orderId)
    {
        if(!CheckTarget(target,point))return null;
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
        if((!requested&&!AutoCastActive)||Level<1||IsDisabled||IsTechTreeLocked||CdRemaining>0
            ||!CheckTarget(target,target?.Pos??default)||Owner.Mana<ManaCost)return;
        // 4ff530 records DataA in the attack description and pays once at
        // release. In-flight arrows cannot change when autocast/level changes.
        Owner.Mana-=ManaCost;
        if(requested)_manualCommand=null;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.BlackArrow=true;
        execution.BlackArrowBonus=BonusDamage;
        execution.BlackArrowAbility=this;
        return;
    }
    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData damage)
    {
        // Compatibility for direct damage-hook callers; weapon attacks retain
        // their launch context and skip this hook at impact.
        if(damage.IsAttack)damage.BonusAmount+=BonusDamage;
    }
    public void ApplyMark(UnitLegacy victim)
    {
        if(victim?.Alive!=true||victim.IsHero||victim.IsBuilding||victim.Is(Classification.Mechanical)
            ||victim.Is(Classification.Ancient))return;
        foreach(var old in victim.Abilities.OfType<RuntimeBlackArrowMarkBuff>().ToArray())
            victim.RemoveAbility(old);
        // Native 4bf5b0 reads the current level when constructing the mark;
        // only the selected attack's bonus/model are launch snapshots here.
        int level=Math.Max(1,Level);
        var mark=new RuntimeBlackArrowMarkBuff(objects,Owner,
            RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",level),
            SummonedUnitCount,SummonedUnitDuration){Caster=Owner,SourceAbility=this};
        string rawcode=BuffRawcodes.FirstOrDefault()??"BNba";
        var data=objects?.GetBuff(rawcode);
        if(data!=null)mark.BindBuffObjectData(rawcode,data,level,Owner,this);
        else mark.BindObjectData(rawcode,ObjectData,level);
        mark.ApplyDuration(MarkDuration,MarkDuration);victim.AddAbility(mark);
    }
}


public sealed class RuntimeBlackArrowMarkBuff : Buff
{
    War3ObjectData _objects;
    UnitLegacy _source;
    string _unitId;
    int _count;
    float _summonDuration;
    public RuntimeBlackArrowMarkBuff(War3ObjectData objects,UnitLegacy source,
    string unitId,int count,float summonDuration) { _objects=objects; _source=source; _unitId=unitId; _count=count; _summonDuration=summonDuration; _positive=false; }

    bool _consumed;
    public override string Name=>"黑暗之箭";
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    public override void OnDeath()
    {
        if(!_consumed&&(Permanent||RemainingSeconds>0)&&_source?.World==Owner.World)
        {
            _consumed=true;
            for(int i=0;i<_count;i++)
                RuntimeAbilityFactory.SpawnSummoned(_objects,_source,_unitId,Owner.Pos,_summonDuration);
        }
        base.OnDeath();
    }
}
