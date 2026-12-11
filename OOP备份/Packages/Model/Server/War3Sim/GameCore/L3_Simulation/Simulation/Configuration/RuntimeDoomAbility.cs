using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityDoom（ANdo）：不可自动驱散的沉默、周期伤害和死亡召唤。</summary>


public sealed class RuntimeDoomAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeDoomAbility(War3ObjectData objects) { this.objects = objects;  }
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DamagePerSecond { get; private set; }
    public int SummonCount { get; private set; }
    public float SummonedUnitDuration { get; private set; }
    public int MaximumCreepLevel { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";
    public string DoomBuffRawcode { get; private set; }="";

    public void RefreshDoomData()
    {
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        int configuredSummonCount=Math.Max(0,(int)RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        SummonedUnitDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        MaximumCreepLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataD",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        SummonedUnitRawcode=TrimRawcode(RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level));
        // 5b7da0 converts DataB to the death callback's count (+110).
        // The ANdo rawcode has no separate zero-count fallback.
        SummonCount=string.IsNullOrWhiteSpace(SummonedUnitRawcode)?0:configuredSummonCount;
        DoomBuffRawcode=TrimRawcode(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    static string TrimRawcode(string value)=>
        value?.Length>4?value[..4]:value??"";
    public override void OnLevelUp()=>RefreshDoomData();
    public override void OnLevelDown()=>RefreshDoomData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true
        &&!target.IsHero
        &&(target.PlayerId is >=0 and <12||MaximumCreepLevel<=0
            ||target.TypeLevel<=MaximumCreepLevel)
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        foreach(RuntimeDoomBuff existing in target.Abilities
                    .OfType<RuntimeDoomBuff>()
                    .Where(buff=>buff.Rawcode.Equals(DoomBuffRawcode,
                        StringComparison.OrdinalIgnoreCase)).ToArray())
            target.RemoveAbility(existing);
        var buff=new RuntimeDoomBuff(objects,DamagePerSecond,SummonCount,
            SummonedUnitRawcode,SummonedUnitDuration,Owner.PlayerId,Owner.Team){Caster=Owner,SourceAbility=this};
        BuffTypeData data=objects?.GetBuff(DoomBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(DoomBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(DoomBuffRawcode,ObjectData,Math.Max(1,Level));
        // ★ Dur=0/HeroDur=0 在原版是**永久** debuff(沉默+DoT 直到目标死亡),
        //   不能按 0 算到期 tick —— 那会让 buff 下一拍自删, 沉默/每秒 DoT/
        //   死亡召唤末日守卫全部近乎不生效(差异 D-01)。ApplyDuration 统一处理。
        buff.ApplyDuration(NormalDuration,HeroDuration);
        target.AddAbility(buff);
    }
}


public sealed class RuntimeDoomBuff : Buff

{
    readonly War3ObjectData _objects;
    readonly float _damagePerSecond;
    readonly int _summonCount;
    readonly string _summonedUnitRawcode;
    readonly float _summonedUnitDuration;
    readonly int? _summonPlayerOverride;
    readonly int? _summonTeamOverride;
    public RuntimeDoomBuff(War3ObjectData objects,float damagePerSecond,
    int summonCount,string summonedUnitRawcode,float summonedUnitDuration,
    int? summonPlayer=null,int? summonTeam=null) { _objects=objects; _damagePerSecond=damagePerSecond; _summonCount=summonCount; _summonedUnitRawcode=summonedUnitRawcode; _summonedUnitDuration=summonedUnitDuration; _summonPlayerOverride=summonPlayer; _summonTeamOverride=summonTeam; _magic=false; }

    double _nextDamageAt,_damageEndsAt;
    bool _initialPulse;
    int _summonPlayer,_summonTeam;
    public override bool AutoDispel=>false;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Doom")??"Doom";
    protected override void OnBuffAdd()
    {
        double start=Owner.World.Tick*(double)World.TickSeconds;
        // 5CA570 -> 512980 registers d01e2 after .01s. 513A00 submits a
        // full packet there and then schedules d01c1 every second.
        _nextDamageAt=start+.01;
        _damageEndsAt=Permanent?double.PositiveInfinity:start+Math.Max(0,Duration);
        _initialPulse=true;
        // 5b7da0 caches the source player in CBuffDoom+108. The death
        // callback uses that player even after owner changes/source loss.
        _summonPlayer=_summonPlayerOverride??Caster?.PlayerId??Owner.PlayerId;
        _summonTeam=_summonTeamOverride??Caster?.Team??Owner.Team;
        Owner.AddState(StateModType.Silence);
    }
    public override void OnAdd()
    {
        base.OnAdd();
        RefreshExpiration(roundUp:true);
    }
    protected override void OnBuffRemove()=>Owner.RemoveState(StateModType.Silence);
    public override void OnTick(float dt)
    {
        double now=Owner.World.Tick*(double)World.TickSeconds;
        while(now+.000001>=_nextDamageAt&&_nextDamageAt<_damageEndsAt
            &&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            _nextDamageAt+=1;
            bool suppressReaction=!_initialPulse;
            _initialPulse=false;
            Owner.TakeDamage(new DamageData
            {
                Source=Caster?.Removed==true?null:Caster,
                Amount=_damagePerSecond,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Universal,
                // 513D90 derives bit2 from the initial-event marker, which
                // 513A00 clears after the first pulse. Zero packets also run.
                SuppressAttackReaction=suppressReaction,
            });
        }
        // 永久 buff(Permanent)由基类豁免时间到期, 这里仍要走到 base 以便
        // 非永久场景按 Dur 正常结束。Owner 死亡时不再续 base(死亡会移除本 buff)。
        if(Owner.Alive)base.OnTick(dt);
    }
    public override void OnDeath()
    {
        UnitLegacy source=Caster?.World==Owner.World?Caster:Owner;
        if(source?.World!=null&&_summonCount>0)
            for(int index=0;index<_summonCount;index++)
                RuntimeAbilityFactory.SpawnSummoned(_objects,source,
                    _summonedUnitRawcode,Owner.Pos,_summonedUnitDuration,
                    ownerPlayerId:_summonPlayer,ownerTeam:_summonTeam);
        // CBuffDoom +284=5cd150 sets unit+5c bits1000|2000 even when
        // DataB is zero or creation fails: no revival and exploded death.
        Owner.Death.RevivalForbidden=true;
        Owner.Death.Explodes=true;
        base.OnDeath();
    }
}
