using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityPoisonAttack（Apoi）：命中后施加 DataA 毒伤与 DataB/DataC 双减速。
/// Buff 与技能紧密关联，放在同一文件。
/// </summary>


public sealed class RuntimePoisonAttackAbility(War3ObjectData objects) : Ability
{
    public int AttackEffectPriority=>0x18; // 543660 / 623fd0.
    TargetFlags _allowedTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public float DamagePerSecond { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string PoisonBuffRawcode { get; private set; }="";

    public void RefreshPoisonAttackData()
    {
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        PoisonBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level).SplitConfig(',',
            StringSplitOptions.RemoveEmptyEntries
                |StringSplitOptions.TrimEntries).FirstOrDefault()??"";
        if(PoisonBuffRawcode.Length>4)PoisonBuffRawcode=PoisonBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        else
        {
            if((_allowedTargets&TargetRules.Relations)==0)
                _allowedTargets|=TargetFlags.Enemy;
            if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
                _allowedTargets|=TargetFlags.Alive;
        }
    }
    public override void OnLevelUp()=>RefreshPoisonAttackData();
    public override void OnLevelDown()=>RefreshPoisonAttackData();
    public void PrepareAttack(UnitLegacy target)
    {
        if(Level<1||IsDisabled||IsRuntimeLocked||Owner==null||target?.Alive!=true)return;
        // The poison component attached to an item is dispatched by that
        // item's selected payload, not as a second competing ability.
        if(SourceItem!=null&&Owner.Abilities.Items.OfType<RuntimeItemOrbAbility>()
            .Any(a=>ReferenceEquals(a.SourceItem,SourceItem)))return;
        UnitPoisonAttack poison=War3UnitBridge.GetOrAddPoisonAttack(Owner);
        if(poison==null)return;
        poison.BuffRawcode=PoisonBuffRawcode;
        poison.NormalDuration=NormalDuration;
        poison.HeroDuration=HeroDuration;
        poison.Targets=_allowedTargets;
        poison.Ability=this;
        return;
    }
    public void ApplyPoisonHit(UnitLegacy target,float dealt,UnitLegacy source=null)
    {
        source??=Owner;
        if(dealt<=0||target?.Alive!=true
            ||!target.CanBeTargetedBy(source,_allowedTargets))return;
        UnitPoison existing=War3UnitBridge.FindPoison(target);
        if(existing!=null&&ReferenceEquals(existing.SourceAbility,this))
            War3UnitBridge.RemovePoison(target);
        float duration=target.IsHero?HeroDuration:NormalDuration;
        War3UnitBridge.ApplyPoison(target,this,source,PoisonBuffRawcode,
            DamagePerSecond,MoveSpeedReduction,AttackSpeedReduction,duration);
        var display=new AbilityDisplayBuff(false);
        BuffTypeData data=objects?.GetBuff(PoisonBuffRawcode);
        if(data!=null)display.BindBuffObjectData(PoisonBuffRawcode,data,
            Math.Max(1,Level),source,this);
        else display.BindObjectData(PoisonBuffRawcode,ObjectData,Math.Max(1,Level));
        display.Duration=duration;
        display.Permanent=duration<=0;
        target.AddAbility(display);
    }
}
