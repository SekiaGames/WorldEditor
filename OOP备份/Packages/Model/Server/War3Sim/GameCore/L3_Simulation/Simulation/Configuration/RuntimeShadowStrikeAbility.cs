using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Shadow Strike（AEsh）：DataE 初伤，DataA 每 Cast 秒伤害，
/// DataB/DataC 分别降低移动和攻击速度，DataD 控制减速恢复曲线。
/// </summary>


public sealed class RuntimeShadowStrikeAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float DecayingDamage { get; private set; }
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public float DamageInterval { get; private set; }
    public float SlowRecoveryPower { get; private set; }
    public float InitialDamage { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string ShadowStrikeBuffRawcode { get; private set; }="";

    public void RefreshShadowStrikeData()
    {
        int level=Math.Max(1,Level);
        DecayingDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        DamageInterval=Math.Max(World.TickSeconds,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"Cast",level,1));
        SlowRecoveryPower=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,1);
        InitialDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        ShadowStrikeBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshShadowStrikeData();
    public override void OnLevelDown()=>RefreshShadowStrikeData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||target?.Alive!=true)return;
        // 4ee5c0 selects target duration before constructing the missile.
        var payload=new Payload(InitialDamage,DecayingDamage,DamageInterval,
            MoveSpeedReduction,AttackSpeedReduction,SlowRecoveryPower,
            target.UsesHeroSpellRules?HeroDuration:NormalDuration,
            ShadowStrikeBuffRawcode,Math.Max(1,Level),ObjectData);
        var shot=new Shot(this,objects,Owner,payload);
        if(!string.IsNullOrWhiteSpace(MissileArt)&&MissileSpeed>0)
            War3AbilityMissileOps.Create(Owner.World, Owner,target,
                MissileArt,MissileSpeed,MissileArc,shot.Apply,homing:MissileHoming);
        else shot.Apply(Owner.World,target);
    }

    readonly struct Payload
    {
        public readonly float Initial;
        public readonly float Poison;
        public readonly float Period;
        public readonly float Move;
        public readonly float Attack;
        public readonly float RecoveryPower;
        public readonly float Duration;
        public readonly string Rawcode;
        public readonly int Level;
        public readonly IRuntimeObjectData AbilityData;

        public Payload(float Initial, float Poison, float Period, float Move, float Attack,
            float RecoveryPower, float Duration, string Rawcode, int Level,
            IRuntimeObjectData AbilityData)
        {
            this.Initial = Initial;
            this.Poison = Poison;
            this.Period = Period;
            this.Move = Move;
            this.Attack = Attack;
            this.RecoveryPower = RecoveryPower;
            this.Duration = Duration;
            this.Rawcode = Rawcode;
            this.Level = Level;
            this.AbilityData = AbilityData;
        }
    }

readonly struct Shot
    {
        readonly RuntimeShadowStrikeAbility ability;
        readonly War3ObjectData objects;
        readonly UnitLegacy source;
        readonly Payload payload;

        public Shot(RuntimeShadowStrikeAbility ability,War3ObjectData objects,UnitLegacy source,Payload payload)
        {
            this.ability=ability;
            this.objects=objects;
            this.source=source;
            this.payload=payload;
        }

        public void Apply(World world,UnitLegacy target)
        {
            if(target?.Alive!=true||target.Invulnerable)return;
            UnitLegacy caster=source.Removed?null:source;
            if(payload.Initial>0)
            {
                float dealt=target.TakeDamage(new DamageData
                {
                    Source=caster,Amount=payload.Initial,
                    AttackType=AttackType.Spells,DamageType=DamageType.Magic,
                });
                FloatingText.ShowShadowStrike(target,dealt,initial:true);
            }
            if(!target.Alive)return;
            foreach(RuntimeShadowStrikeBuff existing in target.Abilities
                        .OfType<RuntimeShadowStrikeBuff>().ToArray())target.RemoveAbility(existing);
            var buff=new RuntimeShadowStrikeBuff(payload.Poison,payload.Period,payload.Move,payload.Attack,payload.RecoveryPower)
                {Caster=caster,SourceAbility=ability};
            BuffTypeData data=objects?.GetBuff(payload.Rawcode);
            if(data!=null)buff.BindBuffObjectData(payload.Rawcode,data,payload.Level,caster,ability);
            else buff.BindObjectData(payload.Rawcode,payload.AbilityData,payload.Level);
            buff.Duration=payload.Duration;target.AddAbility(buff);
        }
    }

    static string Normalize(string rawcode)=>string.IsNullOrWhiteSpace(rawcode)
        ||rawcode=="-"?"":rawcode.Length>4?rawcode[..4]:rawcode;
}


public sealed class RuntimeShadowStrikeBuff
    : Buff
{
    float _decayingDamage;
    float _damageInterval;
    float _moveSpeedReduction;
    float _attackSpeedReduction;
    float _recoveryPower;
    public RuntimeShadowStrikeBuff(float decayingDamage,
    float damageInterval,float moveSpeedReduction,float attackSpeedReduction,float recoveryPower=1) { _decayingDamage=decayingDamage; _damageInterval=damageInterval; _moveSpeedReduction=moveSpeedReduction; _attackSpeedReduction=attackSpeedReduction; _recoveryPower=recoveryPower; _positive=false; }

    double _startedAt,_endsAt,_nextDamageAt,_nextRecoveryAt;
    float _fullMove;
    float _appliedMove;
    float _appliedAttack;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Shadow Strike")??"Shadow Strike";

    protected override void OnBuffAdd()
    {
        _fullMove=Owner.MoveSpeedBase*_moveSpeedReduction;
        _appliedMove=_fullMove;
        _appliedAttack=_attackSpeedReduction;
        Owner.SpeedBonus-=_appliedMove;
        Owner.AttackSpeedBonusPct-=_appliedAttack;
        _startedAt=Owner.World.Tick*(double)World.TickSeconds;
        _endsAt=Permanent?double.PositiveInfinity:_startedAt+Math.Max(0,Duration);
        _nextDamageAt=_startedAt+Math.Max(World.TickSeconds,_damageInterval);
        _nextRecoveryAt=_startedAt+1;
    }

    public override void OnAdd(){base.OnAdd();RefreshExpiration(roundUp:true);}

    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_appliedMove;
        Owner.AttackSpeedBonusPct+=_appliedAttack;
        _appliedMove=0;
        _appliedAttack=0;
    }

    public override void OnTick(float dt)
    {
        double now=Owner.World.Tick*(double)World.TickSeconds;
        // 4faa70 arms an independent repeating 1s timer. 4e4ed0 computes
        // remaining^DataD / duration^DataD, with values below .001 zeroed.
        while(now+.000001>=_nextRecoveryAt&&_nextRecoveryAt<_endsAt
            &&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            float factor=Duration<.001f||Permanent?0:
                MathF.Pow((float)Math.Abs(Duration-(_nextRecoveryAt-_startedAt)),_recoveryPower)
                /MathF.Pow(Duration,_recoveryPower);
            if(MathF.Abs(factor)<.001f)factor=0;
            factor=Math.Max(0,factor);
            float move=_fullMove*factor,attack=_attackSpeedReduction*factor;
            Owner.SpeedBonus+=_appliedMove-move;
            Owner.AttackSpeedBonusPct+=_appliedAttack-attack;
            _appliedMove=move;_appliedAttack=attack;
            _nextRecoveryAt+=1;
        }
        while(now+.000001>=_nextDamageAt&&_nextDamageAt<_endsAt
            &&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            _nextDamageAt+=Math.Max(World.TickSeconds,_damageInterval);
            if(_decayingDamage>0)Owner.TakeDamage(new DamageData
            {
                Source=Caster?.Removed==true?null:Caster,
                Amount=_decayingDamage,
                AttackType=AttackType.Spells,
                DamageType=DamageType.ShadowStrike,
            });
            FloatingText.ShowShadowStrike(Owner,_decayingDamage,initial:false);
        }
        if(Owner.Alive)base.OnTick(dt);
    }
}
