using ET.OpenWC3.Pathing;
using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Freezing Breath（Afrz）：攻击建筑后使其在 Dur 内停止攻击与生产。</summary>

public sealed class RuntimeFreezingBreathAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public int AttackEffectPriority=>0x18; // 586fe0 / 586d70.
    public override bool IsPassive=>true;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float Duration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float Radius=>Math.Max(0,GetLevelFloat("Area",0,0));
    public string BuffRawcode=>FreezingBreathAbilitySystem.Normalize(GetLevelString("BuffID",0));
    public TargetFlags CastTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets|TargetFlags.Structure|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        }
    }

    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void PrepareAttack(UnitLegacy target)=>FreezingBreathAbilitySystem.PrepareAttack(this,target);
}

public sealed class RuntimeFreezingBreathBuff : Buff
{
    public RuntimeFreezingBreathBuff() { PausesConstruction = true; _positive=false; }
    protected override void OnBuffAdd()=>FreezingBreathBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>FreezingBreathBuffSystem.OnBuffRemove(this);

    public override string Name=>ObjectData?.GetString("Bufftip","Freezing Breath")
        ??"Freezing Breath";

}

/// <summary>Pulverize（Awar）：普攻按 DataA 概率造成全额/半额两圈范围伤害。</summary>

public sealed class RuntimePulverizeAbility : Ability
{
    // Original 5e3210 table; its rounded five-percent buckets differ from
    // recomputing a modern PRD coefficient (stock 25% uses .0819).
    [StaticField]
    static readonly float[] ProcCoefficients=new uint[]
    {
        0x00000000u,0x3b79096cu,0x3c70d845u,0x3d03126fu,0x3d600d1cu,0x3da7bb30u,0x3de69ad4u,
        0x3e159b3du,0x3e39db23u,0x3e5fa440u,0x3e832ca5u,0x3e973190u,0x3eaaa64cu,0x3ec19653u,
        0x3ed73190u,0x3eebe0dfu,0x3f000000u,0x3f147454u,0x3f2aa64cu,0x3f45460bu,0x3f800000u,
    }.Select(BitConverter.UInt32BitsToSingle).ToArray();
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float Chance=>Math.Clamp(GetLevelFloat("DataA",0,0)/100f,0,1);
    public float ProcBaseChance=>ProcCoefficients[Math.Clamp((int)(GetLevelFloat("DataA",0,0)*.2f+.5f),0,20)];
    public int ProcAttempts=>ProcState()?.Attempts??1;
    internal UnitPulverizeProc ProcState()
    {
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        return unit?.GetComponent<UnitPulverizeProc>() ?? unit?.AddComponent<UnitPulverizeProc>();
    }
    public float Damage=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float FullRadius=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public float HalfRadius=>Math.Max(FullRadius,GetLevelFloat("DataD",0,FullRadius));
    public TargetFlags CastTargets=>GetLevelTargets()|TargetFlags.Alive;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void TryLaunchPulverize(UnitLegacy target)=>PulverizeSystem.TryLaunchPulverize(this,target);
    internal void SpawnPulverizeCasterArt(string art)=>SpawnAttachedArt(art,Owner,CasterAttachments,1.2f);

}

/// <summary>Corrosive Breath（Acor）：攻击建筑后按 DataA 每秒造成 Dur 秒伤害。</summary>

public sealed class RuntimeCorrosiveBreathAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool IsPassive=>true;
    public float DamagePerSecond=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float Duration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public BuffTypeData BuffData(string rawcode)=>objects?.GetBuff(rawcode);
}

public sealed class RuntimeCorrosiveBreathBuff : Buff
{
    readonly float damagePerSecond;
    public RuntimeCorrosiveBreathBuff(float damagePerSecond) { this.damagePerSecond=damagePerSecond; _positive=false; }

    internal float DamagePerSecondValue => damagePerSecond;
    public override string Name=>"Corrosive Breath";
    protected override void OnBuffAdd()=>CorrosiveBreathBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>CorrosiveBreathBuffSystem.OnBuffRemove(this);
}

/// <summary>Dispel/Abolish Magic: target selection and effect polarity are separate.</summary>

public sealed class RuntimeDispelMagicAbility : Ability
{
    internal bool AreaMode=>Area;
    internal bool RemoveBothPolaritiesValue=>RemoveBothPolarities;
    internal bool AutoDispelPrototype=>IsAutoDispelPrototype;
    internal bool IsAutoDispelPrototype=>(ObjectData?.GetString("code",Rawcode)??Rawcode)
        .Equals("Aadm",StringComparison.OrdinalIgnoreCase);
    internal void SpawnDispelArt(string art,UnitLegacy unit)=>SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);
    internal TargetFlags CastTargets=>GetLevelTargets();
    internal readonly bool Area;
    internal bool RemoveBothPolarities=>(ObjectData?.GetString("code",Rawcode)??Rawcode)
        .Equals("Adis",StringComparison.OrdinalIgnoreCase);
    public RuntimeDispelMagicAbility(bool area)=>Area=area;
    public override void OnAdd()
    {
        base.OnAdd();
        if(string.IsNullOrWhiteSpace(OrderId)&&Rawcode.Equals("Adcn",StringComparison.Ordinal))
            OrderId="disenchant";
    }
    protected override bool SpawnTargetArtsOnCast=>!Area;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>Area?AbilityTargetMode.Point:AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>!Area;
    public float SummonedDamage=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float Radius=>Math.Max(0,GetLevelFloat("Area",0,0));
    public bool TryAcquireComputerPoint(out Vec2 point) => DispelMagicAbilitySystem.TryAcquireComputerPoint(this, out point);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point) =>
        DispelMagicAbilitySystem.CheckCanTarget(this, target, point);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point) =>
        DispelMagicAbilitySystem.TryAcquireAutoCastTarget(this, out target, out point);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>DispelMagicAbilitySystem.OnEffect(this,target,point);


}

/// <summary>Possession（Aps2）：限制目标等级，完成后牺牲女妖并永久转移目标。</summary>

public sealed class RuntimePossessionAbility : Ability
{
    internal void AssignChannelTarget(UnitLegacy value)=>ChannelTarget=value;
    internal TargetFlags CastTargets;
    UnitPossession State()=>Owner?.EcsUnit?.GetComponent<UnitPossession>();
    UnitPossession Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitPossession>()??u.AddComponent<UnitPossession>();}return s;}
    internal UnitLegacy CastTarget{get=>State()?.Target;set{var s=Ensure();if(s!=null)s.Target=value;}}
    internal float CastRemaining{get=>State()?.Remaining??0;set{var s=Ensure();if(s!=null)s.Remaining=value;}}
    internal bool AppliedInvulnerable{get=>State()?.TargetInvulnerable??false;set{var s=Ensure();if(s!=null)s.TargetInvulnerable=value;}}
    internal bool AppliedMagicImmune{get=>State()?.TargetMagicImmune??false;set{var s=Ensure();if(s!=null)s.TargetMagicImmune=value;}}
    internal bool AppliedStunned{get=>State()?.TargetStunned??false;set{var s=Ensure();if(s!=null)s.TargetStunned=value;}}
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumLevel=>Math.Max(0,GetLevelInt("DataA",0,0));
    public float ChannelDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    // Pos2 is Damage Amplification, not a channel rate. Original 49aec0
    // multiplies both damage amounts while the channel flag is set.
    public float DamageAmplification=>Math.Max(0,GetLevelFloat("DataB",0,1));
    public bool TargetInvulnerable=>GetLevelInt("DataC",0,0)!=0;
    public bool TargetMagicImmune=>GetLevelInt("DataD",0,0)!=0;
    public override float ExpectedChannelDuration=>CastRemaining>0?CastRemaining:ChannelDuration;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true
        &&!target.IsHero&&target.TypeLevel<=MaximumLevel
        &&target.CanBeTargetedBy(Owner,CastTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>PossessionAbilitySystem.OnEffect(this,target,point);

    internal bool IsStillValidChannelTarget(UnitLegacy target)=>target?.Alive==true&&!target.Removed
        &&!target.IsHero&&target.TypeLevel<=MaximumLevel
        &&Owner?.World!=null&&Owner.World.AreEnemies(Owner,target);
    public override void ModifyIncomingDamage(ref DamageData damage)
    {
        if(!IsChanneling||CastTarget==null)return;
        damage.Amount*=DamageAmplification;damage.BonusAmount*=DamageAmplification;
    }
    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        UnitLegacy possessed=CastTarget;
        ClearChannelProtection();
        CastTarget=null;CastRemaining=0;
        if(!successful||possessed?.Alive!=true||Owner?.Alive!=true)return;
        TransferOwnership(possessed,Owner);
        // Possession consumes the banshee as a unit lifecycle operation; it is
        // not damage and therefore must not be prevented by its channel immunity.
        Owner.Death.Die(Owner);
    }
    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        ClearChannelProtection();
        base.OnRemove();
    }
    void ClearChannelProtection()
    {
        if(AppliedInvulnerable)CastTarget?.RemoveState(StateModType.Invulnerable);
        if(AppliedMagicImmune)CastTarget?.RemoveState(StateModType.MagicImmune);
        if(AppliedStunned)CastTarget?.RemoveState(StateModType.Stun);
        AppliedInvulnerable=false;AppliedMagicImmune=false;AppliedStunned=false;
    }

    internal static void TransferOwnership(UnitLegacy target,UnitLegacy newOwner)
    {
        int previous=target.PlayerId;
        target.PlayerId=newOwner.PlayerId;target.Team=newOwner.Team;
        target.TeamColorIndex=newOwner.TeamColorIndex;target.HasCustomTeamColor=false;
        // Ownership refreshes the new player's alliances without transferring
        // the caster's unit-specific vision grants to the converted unit.
        target.ForceIssue(new COrder(851972));

        EventBus.Fire(target.World, new EventContext { Event=GameEvent.UnitChangedOwner,

            Source=target,Target=target,TriggerUnit=target,TriggerPlayerId=previous,

            PreviousOwnerId=previous });

    }
}

/// <summary>Control Magic（Acmg）：按目标当前生命消耗魔法并夺取召唤单位。</summary>

public sealed class RuntimeControlMagicAbility : Ability
{
    internal War3ObjectData _objects;
    public RuntimeControlMagicAbility() { }
    public RuntimeControlMagicAbility(War3ObjectData objects) { _objects=objects; }
    internal TargetFlags CastTargets=>GetLevelTargets()|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumLevel=>Math.Max(0,GetLevelInt("DataA",0,0));
    public float ManaPerHitPoint=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public bool UsesCurrentLife=>GetLevelInt("DataC",0,1)!=0;
    internal bool IsLegalTarget(UnitLegacy target) => ControlMagicAbilitySystem.IsLegalTarget(this, target);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point) =>
        ControlMagicAbilitySystem.CheckCanTarget(this, target, point);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point) =>
        ControlMagicAbilitySystem.CheckBeforeQueue(this, target, point);
    public bool ChargeControlMagicCost() => ControlMagicAbilitySystem.ChargeControlMagicCost(this);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ControlMagicAbilitySystem.OnEffect(this,target,point);

}

/// <summary>Spell Steal（Asps）：敌方正面 Buff 转给友军，友方负面 Buff 转给敌军。</summary>

public sealed class RuntimeSpellStealAbility : Ability
{
    internal TargetFlags CastTargets=>GetLevelTargets()|TargetFlags.Alive;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public Buff SelectStealableBuff(UnitLegacy target) => SpellStealAbilitySystem.SelectStealableBuff(this, target);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point) =>
        SpellStealAbilitySystem.CheckCanTarget(this, target, point);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point) =>
        SpellStealAbilitySystem.TryAcquireAutoCastTarget(this, out target, out point);
    internal UnitLegacy FindRecipient(UnitLegacy target) => SpellStealAbilitySystem.FindRecipient(this, target);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>SpellStealAbilitySystem.OnEffect(this,target,point);

}
