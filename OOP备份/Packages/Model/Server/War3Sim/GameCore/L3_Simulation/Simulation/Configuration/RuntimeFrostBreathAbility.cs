using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityBreathOfFrost（ACbf）：线形初伤并对命中单位施加持续伤害。</summary>

public sealed class RuntimeFrostBreathAbility(War3ObjectData objects)
    : RuntimeCarrionSwarmAbility
{
    public float DamagePerSecond { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string FrostBuffRawcode { get; private set; }="";

    public void RefreshFrostBreathData()
    {
        RefreshCarrionSwarmData();
        int level=Math.Max(1,Level);
        DamagePerSecond=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        FrostBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(FrostBuffRawcode.Length>4)FrostBuffRawcode=FrostBuffRawcode[..4];
        AppliesOnZeroDamage=DamagePerSecond>0;
    }

    public override void OnLevelUp()=>RefreshFrostBreathData();
    public override void OnLevelDown()=>RefreshFrostBreathData();


    public void ApplyFrostBreathOnHit(UnitLegacy target)
    {
        if(!target.Alive||DamagePerSecond<=0)return;
        foreach(RuntimeFrostBreathBuff old in target.Abilities
                    .OfType<RuntimeFrostBreathBuff>()
                    .Where(buff=>ReferenceEquals(buff.Caster,Owner)).ToArray())
            target.RemoveAbility(old);
        var buff=new RuntimeFrostBreathBuff(DamagePerSecond);
        BuffTypeData data=objects?.GetBuff(FrostBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(
            FrostBuffRawcode,data,Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(
            FrostBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=target.IsHero?HeroDuration:NormalDuration;
        target.AddAbility(buff);
    }
}



sealed class RuntimeFrostBreathBuff : Buff
{
    readonly float damagePerSecond;
    public RuntimeFrostBreathBuff(float damagePerSecond) { this.damagePerSecond = damagePerSecond; _positive = false; }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Breath of Frost")??"Breath of Frost";
    public float DamagePerSecond=>damagePerSecond;
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
    public override void OnTick(float dt)
    {
        float active=Math.Min(Math.Max(0,dt),RemainingSeconds);
        if(active>0&&Owner.Alive)
            Owner.TakeDamage(new DamageData
            {
                Source=Caster,Amount=damagePerSecond*active,
                AttackType=AttackType.Spells,DamageType=DamageType.Magic,
            });
        base.OnTick(dt);
    }
}
