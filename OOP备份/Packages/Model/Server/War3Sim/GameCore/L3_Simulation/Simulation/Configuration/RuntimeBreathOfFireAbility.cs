using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Breath of Fire（ANbf）：扩张直线波造成 DataA 伤害；命中带有
/// Drunken Haze 的单位时追加 DataA(火焰增伤)并施加 DataE 每秒燃烧伤害。
/// </summary>

public sealed class RuntimeBreathOfFireAbility(War3ObjectData objects)
    : RuntimeCarrionSwarmAbility
{
    public float BurnDamagePerSecond { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string BurnBuffRawcode { get; private set; }="";

    public void RefreshBreathOfFireData()
    {
        RefreshCarrionSwarmData();
        int level=Math.Max(1,Level);
        BurnDamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        BurnBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(BurnBuffRawcode.Length>4)BurnBuffRawcode=BurnBuffRawcode[..4];
    }

    public override void OnLevelUp()=>RefreshBreathOfFireData();
    public override void OnLevelDown()=>RefreshBreathOfFireData();

    public Func<UnitLegacy,float> CaptureBreathOfFireDamage()
    {
        float damage=DamagePerTarget;
        return target=>
        {
            float fireIncrease=target.Abilities.OfType<RuntimeDrunkenHazeBuff>()
                .Select(buff=>buff.FireDamageIncrease).DefaultIfEmpty(0).Max();
            return Math.Max(0,damage+fireIncrease);
        };
    }

    public void ApplyBurnOnHit(UnitLegacy target)
    {
        if(!target.Alive||BurnDamagePerSecond<=0
            ||!target.Abilities.OfType<RuntimeDrunkenHazeBuff>().Any())
            return;
        float duration=target.IsHero?HeroDuration:NormalDuration;
        var existing=target.Abilities.OfType<RuntimeBreathOfFireBurnBuff>()
            .FirstOrDefault(buff=>buff.Rawcode.Equals(BurnBuffRawcode,
                StringComparison.OrdinalIgnoreCase));
        if(existing!=null)
        {
            existing.RefreshBurn(BurnDamagePerSecond,duration,Owner,this);
            return;
        }
        var burn=new RuntimeBreathOfFireBurnBuff(BurnDamagePerSecond);
        BuffTypeData data=objects?.GetBuff(BurnBuffRawcode);
        if(data!=null)burn.BindBuffObjectData(BurnBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else burn.BindObjectData(BurnBuffRawcode,ObjectData,Math.Max(1,Level));
        burn.Duration=duration;
        burn.Permanent=duration<=0;
        target.AddAbility(burn);
    }
}



sealed class RuntimeBreathOfFireBurnBuff : Buff
{
    float damagePerSecond;
    public RuntimeBreathOfFireBurnBuff(float damagePerSecond) { this.damagePerSecond = damagePerSecond; _positive = false; }
    double _nextDamageAt,_burnEndsAt;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Breath of Fire")??"Breath of Fire";
    public float DamagePerSecond=>damagePerSecond;

    public bool RefreshBurn(float damage,float duration,UnitLegacy caster,Ability source)
    {
        double now=Owner.World.Tick*(double)World.TickSeconds;
        float remaining=(float)Math.Max(0,_burnEndsAt-now);
        // 514580 compares remaining damage, not just DPS or duration.
        // A stopped expiration timer rejects positive-duration replacements.
        if(duration>0&&(Permanent||remaining*damagePerSecond>duration*damage))return false;
        damagePerSecond=damage;Caster=caster;SourceAbility=source;
        Permanent=duration<=0;
        Duration=Permanent?0:Math.Max(remaining,duration);
        _burnEndsAt=Permanent?double.PositiveInfinity:now+Duration;
        RefreshExpiration(roundUp:true);
        // 514320 extends expiry; it never restarts the independent .01/1s pulse.
        return true;
    }

    // CBuffBreathOfFire starts d01e2 after .01s, then d01c1 every 1s.
    protected override void OnBuffAdd()
    {
        double start=Owner.World.Tick*(double)World.TickSeconds;
        _nextDamageAt=start+.01;
        _burnEndsAt=Permanent?double.PositiveInfinity:start+Math.Max(0,Duration);
    }
    public override void OnAdd()
    {
        base.OnAdd();
        // Preserve timer deadlines inside a coarse frame before expiring.
        RefreshExpiration(roundUp:true);
    }
    protected override void OnBuffRemove() { }

    public override void OnTick(float dt)
    {
        double now=Owner.World.Tick*(double)World.TickSeconds;
        while(now+.000001>=_nextDamageAt&&_nextDamageAt<_burnEndsAt
            &&Owner.Alive&&Owner.Abilities.Contains(this))
        {
            _nextDamageAt+=1;
            if(damagePerSecond>0)Owner.TakeDamage(new DamageData
            {
                Source=Caster?.Removed==true?null:Caster,
                Amount=damagePerSecond,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Fire,
            });
        }
        base.OnTick(dt);
    }
}
