using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Drain（AHdr）：按 DataC 间隔抽取生命/法力。敌对目标把实际抽取量交给
/// 施法者；DataD/DataE 是对友军反向输送时的速率。
/// 原生模板的九个 Buff 依次覆盖施法者、目标和奖励生命/法力的表现组合。
/// </summary>


public sealed class RuntimeDrainAbility : Ability
{
    readonly War3ObjectData objects;
    TargetFlags _allowedTargets;
    // CAbilityDrain's native order getter is 852487 (drain).
    public RuntimeDrainAbility(War3ObjectData objects)
    {this.objects=objects;OrderId="drain";}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    UnitDrainChannel Channel()
    {
        Unit unit = Owner == null ? null : Owner.EcsUnit;
        return unit?.GetComponent<UnitDrainChannel>() ?? unit?.AddComponent<UnitDrainChannel>();
    }

    public override float ExpectedChannelDuration
    {
        get { UnitDrainChannel c = Channel(); return c != null && c.Remaining > 0 ? c.Remaining : NormalDuration; }
    }
    public float HitPointsDrained { get; private set; }
    public float ManaPointsDrained { get; private set; }
    public float DrainInterval { get; private set; }
    public float LifeTransferred { get; private set; }
    public float ManaTransferred { get; private set; }
    public float BonusLifeFactor { get; private set; }
    public float BonusLifeDecay { get; private set; }
    public float BonusManaFactor { get; private set; }
    public float BonusManaDecay { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public float MaximumRange { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshDrainData()
    {
        int level=Math.Max(1,Level);
        HitPointsDrained=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        ManaPointsDrained=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        DrainInterval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,1));
        LifeTransferred=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        ManaTransferred=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        BonusLifeFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataF",level,0));
        BonusLifeDecay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataG",level,0));
        BonusManaFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataH",level,0));
        BonusManaDecay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataI",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        MaximumRange=Math.Max(CastRange,ConfiguredAreaOfEffect);
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Organic
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshDrainData();
    public override void OnLevelDown()=>RefreshDrainData();
    public override void OnDisabledStateChanged()
    {if((IsDisabled||IsRuntimeLocked)&&IsCasting)CancelCast();}
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true||!target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true))
            return false;
        bool allied=Owner.World?.AreAllied(Owner,target)??target.Team==Owner.Team;
        float lifeRate=allied?LifeTransferred:HitPointsDrained;
        float manaRate=allied?ManaTransferred:ManaPointsDrained;
        bool hasLifeValue=lifeRate>0&&(allied
            ?Owner.Life>0&&(target.Life<target.MaxLife||BonusLifeFactor>0)
            :target.Life>0);
        bool hasManaValue=manaRate>0&&(allied
            ?Owner.Mana>0&&target.MaxMana>0
                &&(target.Mana<target.MaxMana||BonusManaFactor>0)
            :target.Mana>0);
        return hasLifeValue||hasManaValue;
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        RemoveRuntimeBuffs();
        UnitDrainChannel c=Channel();
        if(c==null)return;
        c.Target=target;
        c.Remaining=target.UsesHeroSpellRules?HeroDuration:NormalDuration;
        c.IntervalRemaining=DrainInterval;
        string[] buffs=BuffRawcodes.ToArray();
        bool life=HitPointsDrained>0||LifeTransferred>0;
        c.CasterBuff=CreateVisualBuff(Owner,buffs.ElementAtOrDefault(life?1:2));
        c.TargetBuff=CreateVisualBuff(target,buffs.ElementAtOrDefault(life?4:5));
        if(c.CasterBuff!=null)Owner.AddAbility(c.CasterBuff);
        if(c.TargetBuff!=null)target.AddAbility(c.TargetBuff);
        bool mana=ManaPointsDrained>0||ManaTransferred>0;
        int bolt=life&&mana?0:life?1:2;
        c.Beam=SpellLightningVisuals.CreateBeam(Owner.World,Owner,target,
            LightningEffects,bolt,float.MaxValue,fadeOut:false);
        Owner.Flags|=UnitFlags.Channeling;
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        UnitDrainChannel c=Channel();
        if(c==null)return;
        if(Owner.Silenced||IsDisabled||IsRuntimeLocked){FinishChannel(true);return;}
        if(c.Target?.Alive!=true||c.Target.Removed
            ||(MaximumRange>0
                &&Vec2.Dist(Owner.Pos,c.Target.Pos)>MaximumRange))
        {
            FinishChannel(interrupted:true);
            return;
        }
        c.Remaining-=Math.Max(0,dt);
        c.IntervalRemaining-=Math.Max(0,dt);
        int guard=0;
        while(c.IntervalRemaining<=0&&c.Remaining>=0&&guard++<16)
        {
            DrainOnce();
            c.IntervalRemaining+=DrainInterval;
        }
        if(c.Target?.Alive!=true)
            FinishChannel(interrupted:true);
        else if(c.Remaining<=0)
            FinishChannel(interrupted:false);
    }

    void DrainOnce()
    {
        UnitDrainChannel c=Channel();
        if(c==null||c.Target==null)return;
        bool allied=Owner.World?.AreAllied(Owner,c.Target)
            ??c.Target.Team==Owner.Team;
        UnitLegacy source=allied?Owner:c.Target;
        UnitLegacy receiver=allied?c.Target:Owner;
        // ★ D-15: war3mapMisc 的 `DrainTransfersLife` / `DrainTransfersMana`
        //   开关决定生命/法力是否真的传输给施法者。旧实现无条件传输, 完全没有
        //   读这两个开关 —— DotA/RPG 地图把它们关掉(只造成伤害不回血/回蓝)时,
        //   引擎照样全额传输, 生命汲取凭空回血。
        //   现在按开关决定: 关 -> 只造成伤害, 不做任何传输。
        War3GameplayConfig? config=Owner?.World?.GameplayConfig;
        bool transfersLife=config?.DrainTransfersLife??true;
        bool transfersMana=config?.DrainTransfersMana??true;
        float lifeAmount=allied?LifeTransferred:HitPointsDrained;
        if(lifeAmount>0)
        {
            float dealt=source.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=lifeAmount,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Magic,
            });
            if(transfersLife)TransferLife(receiver,dealt);
        }
        float manaAmount=allied?ManaTransferred:ManaPointsDrained;
        if(manaAmount>0&&source.Mana>0)
        {
            float drained=Math.Min(source.Mana,manaAmount);
            source.Mana-=drained;
            if(transfersMana)TransferMana(receiver,drained);
        }
    }

    void TransferLife(UnitLegacy receiver,float amount)
    {
        if(amount<=0)return;
        float room=Math.Max(0,receiver.MaxLife-receiver.Life);
        receiver.Heal(Math.Min(room,amount));
        float bonus=(amount-room)*BonusLifeFactor;
        if(bonus>0)GetBonusBuff(receiver).AddLifeBonus(bonus);
    }

    void TransferMana(UnitLegacy receiver,float amount)
    {
        if(amount<=0)return;
        float room=Math.Max(0,receiver.MaxMana-receiver.Mana);
        float received=Math.Min(room,amount);
        receiver.Mana+=received;
        float bonus=(amount-received)*BonusManaFactor;
        if(bonus>0)GetBonusBuff(receiver).AddManaBonus(bonus);
    }

    RuntimeDrainBonusBuff GetBonusBuff(UnitLegacy receiver)
    {
        UnitDrainChannel c=Channel();
        if(c==null)return null;
        if(c.BonusBuff?.Owner==receiver
            &&receiver.Abilities.Contains(c.BonusBuff))return c.BonusBuff;
        string[] buffs=BuffRawcodes.ToArray();
        bool life=BonusLifeFactor>0;
        c.BonusBuff=new RuntimeDrainBonusBuff(BonusLifeDecay,BonusManaDecay);
        string rawcode=buffs.ElementAtOrDefault(life?7:8)??"";
        BuffTypeData data=objects?.GetBuff(rawcode);
        if(data!=null)c.BonusBuff.BindBuffObjectData(rawcode,data,
            Math.Max(1,Level),Owner,this);
        else c.BonusBuff.BindObjectData(rawcode,ObjectData,Math.Max(1,Level));
        float intervals=MathF.Ceiling(Math.Max(0,c.Remaining)/DrainInterval);
        float lifeTail=BonusLifeDecay>0
            ?LifeTransferred*intervals*BonusLifeFactor/BonusLifeDecay:0;
        float manaTail=BonusManaDecay>0
            ?ManaTransferred*intervals*BonusManaFactor/BonusManaDecay:0;
        c.BonusBuff.Duration=Math.Max(World.TickSeconds,
            c.Remaining+Math.Max(lifeTail,manaTail)+World.TickSeconds);
        receiver.AddAbility(c.BonusBuff);
        return c.BonusBuff;
    }

    ObjectDataBuff CreateVisualBuff(UnitLegacy owner,string rawcode)
    {
        if(string.IsNullOrWhiteSpace(rawcode))return null;
        ObjectDataBuff buff=objects?.CreateBuff(rawcode,Math.Max(1,Level),
            Owner,this,(Channel()?.Remaining??0)+World.TickSeconds);
        return buff;
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        UnitDrainChannel c=Channel();
        if(c!=null){c.Remaining=0;c.IntervalRemaining=0;c.Target=null;}
        RemoveRuntimeBuffs();
    }

    public override void OnRemove()
    {
        if(IsCasting)CancelCast();
        RemoveRuntimeBuffs();
        base.OnRemove();
    }

    void RemoveRuntimeBuffs()
    {
        UnitDrainChannel c=Channel();
        if(c==null)return;
        if(c.Beam.Entity is { } beam)War3ChainLightningBeamSystem.Cancel(beam);c.Beam=default;
        if(c.CasterBuff?.Owner?.Abilities.Contains(c.CasterBuff)==true)
            c.CasterBuff.Owner.RemoveAbility(c.CasterBuff);
        if(c.TargetBuff?.Owner?.Abilities.Contains(c.TargetBuff)==true)
            c.TargetBuff.Owner.RemoveAbility(c.TargetBuff);
        c.CasterBuff=null;
        c.TargetBuff=null;
    }
}


public sealed class RuntimeDrainBonusBuff(
    float lifeDecayPerSecond,float manaDecayPerSecond) : Buff
{
    float _lifeBonus;
    float _manaBonus;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Drain Bonus")??"Drain Bonus";

    protected override void OnBuffAdd() { }

    public void AddLifeBonus(float amount)
    {
        amount=Math.Max(0,amount);
        _lifeBonus+=amount;
        Owner.MaxLifeBonus+=amount;
        Owner.Life+=amount;
    }

    public void AddManaBonus(float amount)
    {
        amount=Math.Max(0,amount);
        _manaBonus+=amount;
        Owner.MaxManaBonus+=amount;
        Owner.Mana+=amount;
    }

    public override void OnTick(float dt)
    {
        DecayLife(Math.Min(_lifeBonus,
            Math.Max(0,lifeDecayPerSecond)*Math.Max(0,dt)));
        DecayMana(Math.Min(_manaBonus,
            Math.Max(0,manaDecayPerSecond)*Math.Max(0,dt)));
        base.OnTick(dt);
    }

    protected override void OnBuffRemove()
    {
        DecayLife(_lifeBonus);
        DecayMana(_manaBonus);
    }

    void DecayLife(float amount)
    {
        if(amount<=0)return;
        _lifeBonus-=amount;
        Owner.MaxLifeBonus-=amount;
        Owner.Life=Math.Min(Owner.Life,Owner.MaxLife);
    }

    void DecayMana(float amount)
    {
        if(amount<=0)return;
        _manaBonus-=amount;
        Owner.MaxManaBonus-=amount;
        Owner.Mana=Math.Min(Owner.Mana,Owner.MaxMana);
    }
}
