using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Bash（AHbh）：普攻按 DataA 概率追加 DataC 伤害并施加限时眩晕。</summary>


public sealed class RuntimeBashAbility(War3ObjectData objects) : Ability
{
    public int AttackEffectPriority=>0xb;
    public bool StopsAttackEffectSelection=>false; // Shared 4c54e0.
    TargetFlags _allowedTargets;
    UnitBashPending State()=>Owner.EcsUnit?.GetComponent<UnitBashPending>();
    // 4C50B0 -> 4B8680 -> 5E3210: rounded five-percent PRD buckets.
    [StaticField]
    static readonly float[] ProcCoefficients=new uint[]
    {
        0x00000000u,0x3b79096cu,0x3c70d845u,0x3d03126fu,0x3d600d1cu,0x3da7bb30u,0x3de69ad4u,
        0x3e159b3du,0x3e39db23u,0x3e5fa440u,0x3e832ca5u,0x3e973190u,0x3eaaa64cu,0x3ec19653u,
        0x3ed73190u,0x3eebe0dfu,0x3f000000u,0x3f147454u,0x3f2aa64cu,0x3f45460bu,0x3f800000u,
    }.Select(BitConverter.UInt32BitsToSingle).ToArray();
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float BashChance { get; private set; }
    public float DamageMultiplier { get; private set; }
    public float BonusDamage { get; private set; }
    public float MissChance { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string BashBuffRawcode { get; private set; }="";

    public void RefreshBashData()
    {
        int level=Math.Max(1,Level);
        BashChance=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0)/100f,0,1);
        DamageMultiplier=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        BonusDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        MissChance=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0)/100f,0,1);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        BashBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(BashBuffRawcode.Length>4)BashBuffRawcode=BashBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _allowedTargets|=TargetFlags.Enemy|TargetFlags.Alive
            |TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshBashData();
    public override void OnLevelDown()=>RefreshBashData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public void PrepareAttack(UnitLegacy target)=>PrepareAttack(target,Owner.Weapons.SelectWeapon(target));
    public void PrepareAttack(UnitLegacy target,Weapon weapon)
    {
        if(State()!=null)State().Pending=false;
        if(target?.Alive!=true||!target.CanBeTargetedBy(Owner,_allowedTargets)||!SelectProc())return;
        bool ranged=weapon.Present&&weapon.WeaponType==WeaponType.Missile
            ||weapon.Present&&Owner.TryGetAttackMissile(weapon,target,out _);
        bool hero=target.UsesHeroSpellRules||target.TypeLevel>5&&objects?.Get(target.TypeId)?.GetString("race")=="creeps";
        UnitAttackExecution execution=War3UnitBridge.CurrentAttackExecution(Owner).Entity;
        if(execution==null)return;
        execution.BashPending=true;
        execution.BashRanged=ranged;
        execution.BashIllusion=Owner.IsIllusion;
        execution.BashBonus=BonusDamage;
        execution.BashMultiplier=DamageMultiplier;
        execution.BashDuration=hero?HeroDuration:NormalDuration;
        execution.BashLevel=Math.Max(1,Level);
        execution.BashBuffId=BashBuffRawcode;
        execution.BashAbility=this;
        return;
    }
    bool SelectProc()
    {
        if(Level<=0||IsDisabled||IsTechTreeLocked||Owner?.World==null)return false;
        UnitBashPending state=State();
        if(state==null)return false;
        int attempts=state.ProcAttempts.TryGetValue(this,out int stored)?stored:1;
        float threshold=ProcCoefficients[Math.Clamp((int)(BashChance*20+.5f),0,20)]*attempts;
        if(Owner.World.AttackProcRng.NextUnit()>threshold)
        {
            state.ProcAttempts[this]=attempts+1;
            return false;
        }
        state.ProcAttempts[this]=1;
        return true;
    }
    public void ApplyOutgoingDamage(UnitLegacy target,ref DamageData damage)
    {
        if(target?.Alive!=true||!target.CanBeTargetedBy(Owner,_allowedTargets))
        {State().Pending=false;return;}
        ApplyBashDamage(ref damage);
    }
    void ApplyBashDamage(ref DamageData damage)
    {
        UnitBashPending state=State();
        if(state==null)return;
        state.Pending=false;
        if(!damage.IsAttack||!SelectProc())return;
        state.Pending=true;
        state.Ranged=damage.IsRanged;
        // 4BFA50/4BFBE0 merge ranged DataC into the attack packet;
        // 4B0460 emits melee DataC separately after the Pause effect.
        if(state.Ranged&&!Owner.IsIllusion)damage.BonusAmount+=BonusDamage;
        if(DamageMultiplier>0)damage.DamageMultiplier*=DamageMultiplier;
    }
    public void BeforeAttackDamage(UnitLegacy target,in DamageData damage)=>ResolvePending(target);
    void ResolvePending(UnitLegacy target)
    {
        UnitBashPending state=State();
        if(Level<=0||state?.Pending!=true)return;
        state.Pending=false;
        if(target?.Alive!=true
            ||!target.CanBeTargetedBy(Owner,_allowedTargets))return;
        // 4B0460 chooses HeroDur through 5E38F0 and queries the BPSE
        // Pause class. Unlike Storm Bolt, zero duration skips this effect.
        bool heroRules=target.UsesHeroSpellRules
            ||target.TypeLevel>5&&objects?.Get(target.TypeId)?.GetString("race")=="creeps";
        float duration=heroRules?HeroDuration:NormalDuration;
        if(duration>0)ApplyPause(target,duration,Owner,Math.Max(1,Level),BashBuffRawcode);
        if(!state.Ranged&&!Owner.IsIllusion&&BonusDamage>0)
            target.TakeDamage(new DamageData
            {
                Source=Owner,Amount=BonusDamage,AttackType=AttackType.Spells,
                DamageType=DamageType.Demolition,
            });
    }
    public void ApplyPause(UnitLegacy target,float duration,UnitLegacy source,int level,string buffId)
    {
        var existing=target.Abilities.OfType<StunBuff>().FirstOrDefault(b=>b.NativeClassId=="BPSE");
        if(existing!=null)
        {
            existing.Caster=source;existing.SourceAbility=this;
            existing.RefreshDuration(duration);
            return;
        }
        var stun=new StunBuff(duration){NativeClassId="BPSE"};
        BuffTypeData data=objects?.GetBuff(buffId);
        if(data!=null)stun.BindBuffObjectData(buffId,data,level,source,this);
        stun.Duration=duration;
        target.AddAbility(stun);
    }
}
