using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityBreathOfFrost（ACbf）：线形初伤并对命中单位施加持续伤害。</summary>

public sealed class RuntimeFrostBreathAbility(War3ObjectData objects)
    : RuntimeCarrionSwarmAbility
{
    public float DamagePerSecond => Math.Max(0, GetLevelFloat("DataE", 0, 0f));
    public float NormalDuration => Math.Max(0, GetLevelFloat("Dur", 0, 0f));
    public float HeroDuration => Math.Max(0, GetLevelFloat("HeroDur", 0, NormalDuration));
    public string FrostBuffRawcode { get; private set; }="";

    public void RefreshFrostBreathData()
    {
        RefreshCarrionSwarmData();
        int level=Math.Max(1,Level);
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



public sealed class RuntimeFrostBreathBuff : Buff
{
    readonly float damagePerSecond;
    public RuntimeFrostBreathBuff(float damagePerSecond) { this.damagePerSecond = damagePerSecond; _positive = false; }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Breath of Frost")??"Breath of Frost";
    public float DamagePerSecond=>damagePerSecond;
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
}
