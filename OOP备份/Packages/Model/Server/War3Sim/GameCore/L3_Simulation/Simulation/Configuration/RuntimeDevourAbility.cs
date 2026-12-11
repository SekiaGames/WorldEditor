using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityDevour（Adev）：吞入一个非英雄地面敌军并持续消化。</summary>


public sealed class RuntimeDevourAbility : Ability
{
    TargetFlags _allowedTargets;
    UnitDevourState State()=>Owner?.EcsUnit?.GetComponent<UnitDevourState>();
    UnitDevourState Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitDevourState>()??u.AddComponent<UnitDevourState>();}return s;}
    float _damageClock;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    // Advc is the cargo/digestion data provider, never a second cast button.
    public override bool IsPassive=>ObjectData?.GetString("code",ObjectData.BaseId)
        .Equals("Advc",StringComparison.OrdinalIgnoreCase)==true||base.IsPassive;
    public int MaximumUnitLevel { get; private set; }
    public float DamagePerSecond { get; private set; }

    public void RefreshDevourData()
    {
        int level=Math.Max(1,Level);
        // 物编 Adev 实测 DataA=5(可吞噬单位等级上限, 非零) -> 计数中性值行为不变。
        MaximumUnitLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0));
        // Adev's damage is supplied by the caster's Advc cargo ability (DataC),
        // as its original tooltip states. Adev.DataB is deliberately empty.
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        Ability cargo=Owner?.Abilities.FirstOrDefault(ability=>ability.ObjectData
            ?.GetString("code",ability.ObjectData.BaseId)
            .Equals("Advc",StringComparison.OrdinalIgnoreCase)==true);
        if(cargo!=null)DamagePerSecond=Math.Max(0,cargo.GetLevelFloat("DataC"));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Enemy
                |TargetFlags.NonHero|TargetFlags.Organic|TargetFlags.Alive
                |TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshDevourData();
    public override void OnLevelDown()=>RefreshDevourData();
    public override void OnAdd()=>RefreshDevourData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
    {
        if(IsPassive||State()?.Devoured?.Alive==true||target==null||target.IsHero||target.IsBuilding
            ||target.TypeLevel>MaximumUnitLevel)return false;
        return target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        UnitDevourState state=Ensure();
        if(state==null)return;
        state.Devoured=target;
        state.WasHidden=target.Hidden;
        state.WasPaused=target.State.Paused;
        state.WasUntargetable=target.Untargetable;
        state.PathingEnabled=target.PathingEnabled;
        target.ForceIssue(new COrder(851972));
        if(state.PathingEnabled)target.World.SetUnitPathing(target,false);
        target.Hidden=true;
        target.State.Paused=true;
        target.Untargetable=true;
        target.Pos=Owner.Pos;
        _damageClock=0;
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        UnitDevourState state=State();
        if(state?.Devoured==null)return;
        if(Owner?.Alive!=true||Owner.Removed)
        {
            ReleaseDevouredUnit(removeDead:false);
            return;
        }
        if(!state.Devoured.Alive||state.Devoured.Removed)
        {
            ReleaseDevouredUnit(removeDead:true);
            return;
        }
        state.Devoured.Pos=Owner.Pos;
        _damageClock+=Math.Max(0,dt);
        while(_damageClock>=1f&&state.Devoured?.Alive==true)
        {
            _damageClock-=1f;
            state.Devoured.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=DamagePerSecond,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Magic,
            });
        }
    }

    public override void OnDeath()=>ReleaseDevouredUnit(removeDead:false);
    public override void OnRemove()=>ReleaseDevouredUnit(removeDead:false);

    void ReleaseDevouredUnit(bool removeDead)
    {
        UnitDevourState state=State();
        UnitLegacy target=state?.Devoured;
        if(state!=null)state.Devoured=null;
        if(target==null||target.Removed)return;
        if(removeDead||!target.Alive)
        {
            target.World?.RemoveUnitSilent(target);
            return;
        }
        target.Hidden=state.WasHidden;
        target.State.Paused=state.WasPaused;
        target.Untargetable=state.WasUntargetable;
        target.Pos=Owner?.Pos??target.Pos;
        // 自创能力, 原生无对应事件 ⇒ 不做位置合法化环搜 (EP28 §6.1 #4)。
        if(state.PathingEnabled&&target.World!=null)
        {
            target.World.SetUnitPathing(target,true);
        }
    }
}
