using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityDevour（Adev）：吞入一个非英雄地面敌军并持续消化。</summary>


public sealed class RuntimeDevourAbility : Ability
{
    internal UnitDevourState State()=>Owner?.EcsUnit?.GetComponent<UnitDevourState>();
    internal UnitDevourState Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitDevourState>()??u.AddComponent<UnitDevourState>();}return s;}
    internal float DamageClock;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    // Advc is the cargo/digestion data provider, never a second cast button.
    public override bool IsPassive=>ObjectData?.GetString("code",ObjectData.BaseId)
        .Equals("Advc",StringComparison.OrdinalIgnoreCase)==true||base.IsPassive;
    public int MaximumUnitLevel=>Math.Max(0,GetLevelInt("DataA",0,0));
    public float DamagePerSecond { get {
        Ability cargo=Owner?.Abilities.FirstOrDefault(ability=>ability.ObjectData
            ?.GetString("code",ability.ObjectData.BaseId)
            .Equals("Advc",StringComparison.OrdinalIgnoreCase)==true);
        return cargo!=null?Math.Max(0,cargo.GetLevelFloat("DataC")):Math.Max(0,GetLevelFloat("DataB",0,0)); } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Ground|TargetFlags.Enemy|TargetFlags.NonHero|TargetFlags.Organic|TargetFlags.Alive|TargetFlags.Vulnerable; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
    {
        if(IsPassive||State()?.Devoured?.Alive==true||target==null||target.IsHero||target.IsBuilding
            ||target.TypeLevel>MaximumUnitLevel)return false;
        return target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>DevourAbilitySystem.OnEffect(this,target,point);


    public override void OnDeath()=>ReleaseDevouredUnit(removeDead:false);
    public override void OnRemove()=>ReleaseDevouredUnit(removeDead:false);

    internal void ReleaseDevouredUnit(bool removeDead)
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
