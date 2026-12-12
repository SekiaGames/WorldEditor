using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// 凤凰被动(Aphx/CAbilityPhoenix): 拦截生命耗尽，在同一单位上切换蛋形态并孵化。
/// 蛋被摧毁则停止孵化；显式强制死亡绕过此拦截。
/// 负生命恢复(regenHP<0)由 Health 组件处理并进入生命耗尽分派。
/// </summary>


public sealed class RuntimePhoenixEggBuff : Ability

{
    readonly War3ObjectData _objects;
    public War3ObjectData Objects=>_objects;
    public RuntimePhoenixEggBuff(War3ObjectData objects) { _objects = objects; _isPassiveOverride = true; NativeCommandProviderEmpty = true; }
    public override string Name => "Phoenix Egg";
    bool _morphPending,_morphPauseApplied,_dismissed;
    public UnitLegacy Summoner { get; private set; }
    internal void SetSummoner(UnitLegacy summoner)=>Summoner=summoner;
    internal static void DismissSummonsOf(UnitLegacy summoner)
    {
        if(summoner?.World==null)return;
        foreach(UnitLegacy unit in summoner.World.Units.ToArray())
        {
            var phoenix=unit.GetAbility<RuntimePhoenixEggBuff>();
            if(!unit.Alive||unit.Removed||phoenix?.Summoner!=summoner)continue;
            // 6210e0 -> 6210a0: suppress egg conversion before life 1 -> 0.
            phoenix._dismissed=true;unit.Life=1;unit.Death.QueueZeroLife019F();
        }
    }


    public const string PhoenixRawcode="hphx";
    public const string PhoenixEggRawcode="hpxe";
    public const string PhoenixAbilityRawcode="Aphx";

    public bool TryInterceptNativeDeath()
    {
        UnitLegacy owner = Owner; World w = owner?.World;
        if(w==null||owner.Removed||!owner.Alive||_dismissed)return false;
        // 604260 accepts an already queued morph without issuing it twice.
        if(_morphPending)return true;
        if(IsDisabled||Level<=0||owner.TypeId.Equals(PhoenixEggRawcode,StringComparison.OrdinalIgnoreCase)
            ||_objects?.Get(PhoenixEggRawcode)==null)return false;
        _morphPending=true;
        owner.CancelOrders();owner.Attack?.Reset();
        owner.AddState(StateModType.InternalPause);_morphPauseApplied=true;
        // 604260 -> 3F1360 submits a morph order on this unit. Defer the
        // host type commit until the effect phase, after the lethal debit.
        War3PhoenixOps.BeginTransition(w,this,owner);
        return true;
    }
    internal void CompleteEggTransition(UnitLegacy unit)
    {
        try
        {
            if(unit.Removed||!unit.Alive)return;
            if(!ET.OpenWC3.Game.UnitFactory.ReplaceType(_objects,unit,PhoenixEggRawcode))
            {unit.Death.Die(null);return;}
            // Stock hpxe shares Phoenix.mdx with hphx. Its egg geometry is
            // Stand Alternate, selected by the ability rather than animProps.
            unit.AnimationProperties.Add("alternate");
            unit.Life=unit.MaxLife;
            AttachTo(unit,_objects,Summoner);
            War3PhoenixOps.BeginHatch(unit.World,this,unit,HatchDuration(_objects));
        }
        finally{_morphPending=false;ReleaseMorphPause();}
    }
    void ReleaseMorphPause()
    {
        if(!_morphPauseApplied)return;
        Owner?.RemoveState(StateModType.InternalPause);_morphPauseApplied=false;
    }
    public override void OnDeath(){_morphPending=false;ReleaseMorphPause();base.OnDeath();}

    public static void AttachTo(UnitLegacy phoenix, War3ObjectData data,UnitLegacy summoner=null)
    {
        if (phoenix == null) return;
        if(phoenix.GetAbility<RuntimePhoenixEggBuff>() is {} existing)
        {if(summoner!=null)existing.Summoner=summoner;return;}
        var buff = new RuntimePhoenixEggBuff(data){Summoner=summoner};
        if (data?.GetAbility(PhoenixAbilityRawcode) is {} abilityData)
            buff.BindObjectData(PhoenixAbilityRawcode, abilityData, 1);
        phoenix.AddAbility(buff);
    }

    public static float HatchDuration(War3ObjectData data)
        => Math.Max(0, RuntimeAbilityNumbers.ReadFloat(
            data?.GetAbility("Aphx"), "HeroDur", 1, 10f));

}
