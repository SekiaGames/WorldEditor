using ET.OpenWC3.Pathing;
using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Freezing Breath（Afrz）：攻击建筑后使其在 Dur 内停止攻击与生产。</summary>

public sealed class RuntimeFreezingBreathAbility(War3ObjectData objects) : Ability
{
    public int AttackEffectPriority=>0x18; // 586fe0 / 586d70.
    internal TargetFlags CastTargets;
    public override bool IsPassive=>true;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float Duration { get; private set; }
    public float Radius { get; internal set; }
    public string BuffRawcode { get; private set; }="";

    public void RefreshFreezingBreathData()
    {
        Duration=Math.Max(0,GetLevelFloat("Dur",0,0));
        Radius=Math.Max(0,GetLevelFloat("Area",0,0));
        BuffRawcode=Normalize(GetLevelString("BuffID",0));
        CastTargets=GetLevelTargets();
        CastTargets|=TargetFlags.Structure|TargetFlags.Enemy|TargetFlags.Alive
            |TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshFreezingBreathData();
    public override void OnLevelDown()=>RefreshFreezingBreathData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void PrepareAttack(UnitLegacy target)
    {
        // 586d70 checks target admission before reserving the primary effect.
        // A building-only breath cannot suppress the ordinary frost attack
        // when this missile is aimed at a unit.
        if(IsDisabled||IsTechTreeLocked||Owner==null||target?.Alive!=true
            ||!target.IsBuilding||!target.CanBeTargetedBy(Owner,CastTargets,useHeroSpellRules:true))return;
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.FreezingBreath=true;
        execution.FreezingCenter=target.Pos;
        execution.FreezingDuration=Duration;
        execution.FreezingRadius=Radius;
        execution.FreezingTargets=CastTargets;
        execution.FreezingRawcode=BuffRawcode;
        execution.FreezingBuffData=objects?.GetBuff(BuffRawcode);
        execution.FreezingAbilityData=ObjectData;
        execution.FreezingLevel=Math.Max(1,Level);
        return;
    }

    public void ApplyFreezingHit(UnitLegacy source,UnitLegacy target,in DamageData damage,Vec2 center,
        float duration,float radius,TargetFlags targets,string rawcode,ET.OpenWC3.Game.BuffTypeData buffData,
        ET.OpenWC3.IRuntimeObjectData abilityData,int level,Ability ability)
    {
        if(target?.Alive!=true||target.Removed||!target.IsBuilding
            ||!target.CanBeTargetedBy(source,targets,useHeroSpellRules:true))return;
        if(damage.IsSecondaryAttack&&!WithinArea(source,target,center,radius))return;
        foreach(RuntimeFreezingBreathBuff old in target.Abilities
                .OfType<RuntimeFreezingBreathBuff>().ToArray())
            target.RemoveAbility(old);
        var buff=new RuntimeFreezingBreathBuff { Duration=duration };
        if(buffData!=null)buff.BindBuffObjectData(rawcode,buffData,level,source,ability);
        else buff.BindObjectData(rawcode,abilityData,level);
        buff.Duration=duration;
        target.AddAbility(buff);
    }
    static bool WithinArea(UnitLegacy source,UnitLegacy target,Vec2 center,float radius)
    {
        float effective=ET.StandalonePathing.Core.NativeSoftFloat.Add(radius/32f,
            Math.Max(0,target.CollisionSize)/32f);
        float originX=source.World?.Terrain?.OriginX??0;
        float originY=source.World?.Terrain?.OriginY??0;
        float dx=ET.StandalonePathing.Core.NativeSoftFloat.Add(Cell(target.Pos.X,originX),-Cell(center.X,originX));
        float dy=ET.StandalonePathing.Core.NativeSoftFloat.Add(Cell(target.Pos.Y,originY),-Cell(center.Y,originY));
        float square=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(effective,effective);
        float distance=ET.StandalonePathing.Core.NativeSoftFloat.Add(
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dx,dx),
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(dy,dy));
        return square>distance||Math.Abs(ET.StandalonePathing.Core.NativeSoftFloat.Add(distance,-square))<.001f;
    }
    static float Cell(float value,float origin)=>ET.StandalonePathing.Core.NativeSoftFloat.Add(value,-origin)/32f;
    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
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
    internal TargetFlags CastTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public float Chance { get; private set; }
    public float ProcBaseChance { get; private set; }
    public int ProcAttempts=>ProcState()?.Attempts??1;
    internal UnitPulverizeProc ProcState()
    {
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        return unit?.GetComponent<UnitPulverizeProc>() ?? unit?.AddComponent<UnitPulverizeProc>();
    }
    public float Damage { get; private set; }
    public float FullRadius { get; private set; }
    public float HalfRadius { get; private set; }

    public void RefreshPulverizeData()
    {
        float percent=GetLevelFloat("DataA",0,0);
        Chance=Math.Clamp(percent/100f,0,1);
        ProcBaseChance=ProcCoefficients[Math.Clamp((int)(percent*.2f+.5f),0,20)];
        Damage=Math.Max(0,GetLevelFloat("DataB",0,0));
        FullRadius=Math.Max(0,GetLevelFloat("DataC",0,0));
        HalfRadius=Math.Max(FullRadius,GetLevelFloat("DataD",0,FullRadius));
        CastTargets=GetLevelTargets();
        CastTargets|=TargetFlags.Alive;
    }
    public override void OnLevelUp()=>RefreshPulverizeData();
    public override void OnLevelDown()=>RefreshPulverizeData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void TryLaunchPulverize(UnitLegacy target)=>PulverizeSystem.TryLaunchPulverize(this,target);
    internal void SpawnPulverizeCasterArt(string art)=>SpawnAttachedArt(art,Owner,CasterAttachments,1.2f);

}

/// <summary>Corrosive Breath（Acor）：攻击建筑后按 DataA 每秒造成 Dur 秒伤害。</summary>

public sealed class RuntimeCorrosiveBreathAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool IsPassive=>true;
    public float DamagePerSecond { get; private set; }
    public float Duration { get; private set; }
    public void RefreshCorrosiveBreathData()
    {
        DamagePerSecond=Math.Max(0,GetLevelFloat("DataA",0,0));
        Duration=Math.Max(0,GetLevelFloat("Dur",0,0));
    }
    public override void OnLevelUp()=>RefreshCorrosiveBreathData();
    public override void OnLevelDown()=>RefreshCorrosiveBreathData();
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
    internal TargetFlags CastTargets;
    internal readonly bool Area;
    internal bool RemoveBothPolarities{get;set;}
    public RuntimeDispelMagicAbility(bool area)=>Area=area;
    protected override bool SpawnTargetArtsOnCast=>!Area;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>Area?AbilityTargetMode.Point:AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>!Area;
    public float SummonedDamage { get; internal set; }
    public float Radius { get; internal set; }
    public void RefreshDispelData() => DispelMagicAbilitySystem.RefreshDispelData(this);
    public override void OnLevelUp()=>RefreshDispelData();
    public override void OnLevelDown()=>RefreshDispelData();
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
    public int MaximumLevel { get; internal set; }
    public float ChannelDuration { get; private set; }
    // Pos2 is Damage Amplification, not a channel rate. Original 49aec0
    // multiplies both damage amounts while the channel flag is set.
    public float DamageAmplification { get; private set; }
    public bool TargetInvulnerable { get; private set; }
    public bool TargetMagicImmune { get; private set; }
    public override float ExpectedChannelDuration=>CastRemaining>0?CastRemaining:ChannelDuration;
    public void RefreshPossessionData()
    {
        MaximumLevel=Math.Max(0,GetLevelInt("DataA",0,0));
        DamageAmplification=Math.Max(0,GetLevelFloat("DataB",0,1));
        ChannelDuration=Math.Max(0,GetLevelFloat("Dur",0,0));
        TargetInvulnerable=GetLevelInt("DataC",0,0)!=0;
        TargetMagicImmune=GetLevelInt("DataD",0,0)!=0;
        CastTargets=GetLevelTargets();
        CastTargets|=TargetFlags.Enemy|TargetFlags.NonHero|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshPossessionData();
    public override void OnLevelDown()=>RefreshPossessionData();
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
    internal TargetFlags CastTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumLevel { get; internal set; }
    public float ManaPerHitPoint { get; internal set; }
    public bool UsesCurrentLife { get; internal set; }
    public void RefreshControlMagicData() => ControlMagicAbilitySystem.RefreshControlMagicData(this);
    public override void OnLevelUp()=>RefreshControlMagicData();
    public override void OnLevelDown()=>RefreshControlMagicData();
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
    internal TargetFlags CastTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public void RefreshSpellStealData() => SpellStealAbilitySystem.RefreshSpellStealData(this);
    public override void OnLevelUp()=>RefreshSpellStealData();
    public override void OnLevelDown()=>RefreshSpellStealData();
    public Buff SelectStealableBuff(UnitLegacy target) => SpellStealAbilitySystem.SelectStealableBuff(this, target);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point) =>
        SpellStealAbilitySystem.CheckCanTarget(this, target, point);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point) =>
        SpellStealAbilitySystem.TryAcquireAutoCastTarget(this, out target, out point);
    internal UnitLegacy FindRecipient(UnitLegacy target) => SpellStealAbilitySystem.FindRecipient(this, target);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>SpellStealAbilitySystem.OnEffect(this,target,point);

}
