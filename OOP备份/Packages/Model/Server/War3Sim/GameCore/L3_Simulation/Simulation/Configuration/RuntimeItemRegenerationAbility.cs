﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityItemRegenMana（AIrg）：把物编总恢复量均摊到持续时间。</summary>


public sealed class RuntimeItemRegenerationAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>NoTargetRequired?AbilityTargetMode.None:AbilityTargetMode.Unit;
    public float LifeRegenerationPerSecond { get; private set; }
    public float ManaRegenerationPerSecond { get; private set; }
    public float RegenerationDuration { get; private set; }
    public int FullFlags { get; private set; }
    public bool DispelOnAttack { get; private set; }
    public bool NoTargetRequired { get; private set; }
    public string RegenerationBuffRawcode { get; private set; }="";

    public void RefreshItemRegenerationData()
    {
        int level=Math.Max(1,Level);
        float totalLife=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        float totalMana=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        // AbilityMetaData irl3 is fullFlags, irl4 is no target required,
        // irl5 is dispel on attack. Duration is always the standard Dur field.
        RegenerationDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        // Game.dll stores the amount restored over the whole buff in DataA/B.
        // Dividing here keeps the tick integration independent of simulation Hz.
        float divisor=RegenerationDuration>0?RegenerationDuration:1f;
        LifeRegenerationPerSecond=totalLife/divisor;
        ManaRegenerationPerSecond=totalMana/divisor;
        FullFlags=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,0);
        NoTargetRequired=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataD",level,0)!=0;
        DispelOnAttack=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataE",level,0)!=0;
        RegenerationBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level).SplitConfig(',',
                StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .FirstOrDefault());
    }

    public override void OnLevelUp()=>RefreshItemRegenerationData();
    public override void OnLevelDown()=>RefreshItemRegenerationData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
    {
        if(Owner?.Alive!=true)return false;
        if(NoTargetRequired&&ConfiguredAreaOfEffect>0)return Recipients().Any(CanBenefit);
        UnitLegacy recipient=NoTargetRequired?Owner:target;
        return recipient?.Alive==true&&CheckConfiguredTarget(recipient)&&CanBenefit(recipient);
    }
    bool CanBenefit(UnitLegacy unit)=>unit?.Alive==true
        &&(LifeRegenerationPerSecond>0&&(unit.Life<unit.MaxLife||(FullFlags&1)!=0)
            ||ManaRegenerationPerSecond>0&&(unit.Mana<unit.MaxMana||(FullFlags&2)!=0));
    IEnumerable<UnitLegacy> Recipients()=>RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,ConfiguredAreaOfEffect).Where(u=>u.Alive&&!u.Removed
        &&Vec2.Dist(Owner.Pos,u.Pos)<=ConfiguredAreaOfEffect&&CheckConfiguredTarget(u))
        .OrderBy(u=>u.SimulationId);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(NoTargetRequired&&ConfiguredAreaOfEffect>0)
        {
            foreach(UnitLegacy recipient in Recipients().Where(CanBenefit).ToArray())Apply(recipient);
        }
        else Apply(NoTargetRequired?Owner:target);
    }
    void Apply(UnitLegacy recipient)
    {
        if(recipient?.Alive!=true)return;
        foreach(RuntimeItemRegenerationBuff old in recipient.Abilities
                    .OfType<RuntimeItemRegenerationBuff>().ToArray())
            recipient.RemoveAbility(old);
        var buff=new RuntimeItemRegenerationBuff(
            LifeRegenerationPerSecond,ManaRegenerationPerSecond,DispelOnAttack);
        BuffTypeData data=objects?.GetBuff(RegenerationBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(RegenerationBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else
        {
            buff.BindObjectData("AIrg",ObjectData,Math.Max(1,Level));
            buff.Caster=Owner;
            buff.SourceAbility=this;
        }
        buff.Duration=RegenerationDuration;
        recipient.AddAbility(buff);
    }
    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}


public sealed class RuntimeItemRegenerationBuff(float lifePerSecond,
    float manaPerSecond,bool dispelOnAttack=true) : Buff
{
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Item Regeneration")??"Item Regeneration";
    float _remaining;
    protected override void OnBuffAdd()=>_remaining=Duration;
    protected override void OnBuffRemove(){}
    public override void OnDamaged(ref DamageData damage,float dealt)
    {
        // Healing Salve / Clarity Potion use the shared Game.dll regeneration
        // buff contract: any actual incoming damage dispels the effect.
        if(dispelOnAttack&&dealt>0&&Owner?.Abilities.Items.Contains(this)==true)
            Owner.RemoveAbility(this);
    }
    public override void OnTick(float dt)
    {
        float step=Math.Min(Math.Max(0,_remaining),Math.Max(0,dt));
        if(Owner.Alive)
        {
            Owner.Heal(lifePerSecond*step);
            if(manaPerSecond>0)
                Owner.Mana=MathF.Min(Owner.MaxMana,Owner.Mana+manaPerSecond*step);
        }
        _remaining-=step;
        if(_remaining<=.00001f)Owner.RemoveAbility(this);
    }
}
