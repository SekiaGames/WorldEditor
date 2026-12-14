using System;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeTornadoDamageAbility(War3ObjectData objects) : Ability
{
    public float DamagePerSecond => Math.Max(0, GetLevelFloat("DataA", 0, 0));
    /// <summary>第二圈半径DataB；不强制小于Area。</summary>
    public float InnerRadius => Math.Max(0, GetLevelFloat("DataB", 0, 0));
    /// <summary>第二圈每秒伤害DataC，不与DataA累加。</summary>
    public float InnerDamagePerSecond => Math.Max(0, GetLevelFloat("DataC", 0, 0));
    public float DataD => GetLevelFloat("DataD", 0, 0);
    public float DataE => GetLevelFloat("DataE", 0, 0);
    public float Radius => Math.Max(0, GetLevelFloat("Area", 0, ConfiguredAreaOfEffect));
    public string DamageBuffRawcode
    {
        get
        {
            string rawcode = GetLevelString("BuffID", 0);
            return rawcode.Length > 4 ? rawcode[..4] : rawcode;
        }
    }
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags allowed = GetLevelTargets();
            if (allowed == TargetFlags.None)
                allowed = TargetFlags.Ground | TargetFlags.Air
                    | TargetFlags.Enemy | TargetFlags.Alive | TargetFlags.Vulnerable;
            else if ((allowed & TargetRules.Relations) == 0)
                allowed |= TargetFlags.Enemy;
            if ((allowed & (TargetFlags.Alive | TargetFlags.Dead)) == 0)
                allowed |= TargetFlags.Alive;
            if ((allowed & (TargetFlags.Vulnerable | TargetFlags.Invulnerable)) == 0)
                allowed |= TargetFlags.Vulnerable;
            if ((allowed & (TargetFlags.Hero | TargetFlags.NonHero))
                == (TargetFlags.Hero | TargetFlags.NonHero))
                allowed &= ~(TargetFlags.Hero | TargetFlags.NonHero);
            return allowed;
        }
    }

    public void RefreshTornadoDamageData() => TornadoDamageSystem.Reset(this);

    public override void OnAdd()=>RefreshTornadoDamageData();
    public override void OnLevelUp()=>RefreshTornadoDamageData();
    public override void OnLevelDown()=>RefreshTornadoDamageData();
    // Native +e0 stops the pulse timer; +e4 starts a fresh one-second timer.
    public override void OnDisabledStateChanged()=>TornadoDamageSystem.Reset(this);
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;


    internal void ApplyDamagePulse()
    {
        var world=Owner.World;
        float queryRadius=DamagePerSecond>0?Radius:0;
        if(InnerDamagePerSecond>0)queryRadius=Math.Max(queryRadius,InnerRadius);
        if(DataE>0)queryRadius=Math.Max(queryRadius,DataD);
        if(queryRadius<=0)return;
        using var query=RuntimeSpatialUnitQuery.RentAround(world,Owner.Pos,queryRadius);
        var targets=query.Units;int count=0;
        for(int i=0;i<targets.Count;i++)
        {
            UnitLegacy unit=targets[i];
            if(unit.Alive&&!unit.Removed&&unit.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
                &&Vec2.Dist(Owner.Pos,unit.Pos)<=queryRadius)targets[count++]=unit;
        }
        targets.RemoveRange(count,targets.Count-count);world.SortUnitsBySimulationId(targets);
        foreach(UnitLegacy target in targets)
        {
            float distance=Vec2.Dist(Owner.Pos,target.Pos),bestRadius=float.PositiveInfinity,amount=0;
            SelectRing(Radius,DamagePerSecond,distance,ref bestRadius,ref amount);
            SelectRing(InnerRadius,InnerDamagePerSecond,distance,ref bestRadius,ref amount);
            SelectRing(DataD,DataE,distance,ref bestRadius,ref amount);
            if(amount<=0)continue;
            target.TakeDamage(new DamageData
            {
                Source=Owner,
                Amount=amount,
                AttackType=AttackType.Spells,
                DamageType=DamageType.Magic,
            });
            if(!target.Alive||DamageBuffRawcode.Length!=4)continue;
            foreach(RuntimeTornadoDamageBuff existing in target.Abilities
                        .OfType<RuntimeTornadoDamageBuff>()
                        .Where(buff=>ReferenceEquals(buff.SourceAbility,this))
                        .ToArray())
                target.RemoveAbility(existing);
            var buff=new RuntimeTornadoDamageBuff();
            BuffTypeData buffData=objects?.GetBuff(DamageBuffRawcode);
            if(buffData!=null)buff.BindBuffObjectData(DamageBuffRawcode,
                buffData,Math.Max(1,Level),Owner,this);
            else buff.BindObjectData(DamageBuffRawcode,ObjectData,
                Math.Max(1,Level));
            buff.Duration=1.05f;
            target.AddAbility(buff);
        }
    }
    static void SelectRing(float radius,float damage,float distance,ref float bestRadius,ref float amount)
    {
        // 6af6c0 retains the first ring on equal radii, irrespective of damage.
        if(radius>0&&damage>0&&distance<=radius&&radius<bestRadius)
        {bestRadius=radius;amount=damage;}
    }
}



public sealed class RuntimeTornadoDamageBuff : Buff
{
    public RuntimeTornadoDamageBuff() { _positive=false; }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Tornado Damage")??"Tornado Damage";
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
}
