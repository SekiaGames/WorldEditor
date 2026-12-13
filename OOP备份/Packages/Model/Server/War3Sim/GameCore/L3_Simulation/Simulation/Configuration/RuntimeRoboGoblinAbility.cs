using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>ANrg/ANg1-3: Robo Goblin's reversible DataE strength/DataF armor.</summary>

public sealed class RuntimeRoboGoblinAbility(War3ObjectData objects,string baseCode)
    : RuntimeAlternateFormAbility(objects,baseCode)
{
    Hero _hero;
    private int StrengthValue{get;set;}
    private float ArmorValue{get;set;}
    public int StrengthBonus=>StrengthValue;
    public float ArmorBonus=>ArmorValue;

    public override void OnAdd(){base.OnAdd();SyncStats();}
    public override void OnSpawn(){base.OnSpawn();SyncStats();}
    public override void OnSetUnitType(){base.OnSetUnitType();SyncStats();SyncDemolish();}
    public override void OnLevelUp(){base.OnLevelUp();SyncStats();}
    public override void OnLevelDown(){base.OnLevelDown();SyncStats();}
    public override void OnRemove(){ApplyStats(0,0);base.OnRemove();}

    void SyncDemolish()
    {
        if(Owner==null||objects==null)return;
        var desired=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string rawcode in (objects.Get(Owner.TypeId)?.GetString("abilList","")??"")
            .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            if(!RuntimeAbilityNumbers.ResolveBaseCode(objects.GetAbility(rawcode))
                .Equals("ANde",StringComparison.OrdinalIgnoreCase))continue;
            string upgraded=rawcode;
            foreach(var engineering in Owner.Abilities.OfType<RuntimeEngineeringUpgradeAbility>())
                upgraded=engineering.ResolveUpgradeId(upgraded);
            desired.Add(upgraded);
        }
        // 6777d0/6770b0 declares missing destination skills and removes old
        // unprotected ones. Scope this reconciliation to Robo's Demolish family;
        // hero skills, inventory and unrelated script abilities stay separate.
        foreach(var old in Owner.Abilities.OfType<RuntimeDemolishAbility>().ToArray())
            if(!desired.Contains(old.Rawcode)&&!old.Learnable&&!old.GrantedByItem
                &&!old.IntrinsicMorphPersistence&&old.PermanentReferenceCount<=0)
                Owner.RemoveAbility(old);
        foreach(string rawcode in desired)
        {
            if(Owner.GetAbility(rawcode)!=null)continue;
            var data=objects.GetAbility(rawcode);if(data==null)continue;
            var generic=new ObjectDataAbility();generic.BindObjectData(rawcode,data,1);
            Owner.AddAbility(RuntimeAbilityFactory.Specialize(generic,data,objects,false));
        }
    }

    void SyncStats()
    {
        if(Owner==null)return;
        bool active=Level>0&&IsAlternate;
        // 56d120 uses rawcode's uppercase first byte for the hero branch.
        bool heroType=Owner.TypeId.Length>0&&Owner.TypeId[0] is >= 'A' and <= 'Z';
        int strength=active&&heroType?RuntimeAbilityNumbers.ConvertFloatMiniToInt(
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",Math.Max(1,Level),0)):0;
        float armor=active?RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataF",Math.Max(1,Level),0):0;
        ApplyStats(strength,armor);
    }
    void ApplyStats(int strength,float armor)
    {
        Hero hero=Owner?.GetAbility<Hero>();
        if(_hero!=null&&!ReferenceEquals(_hero,hero))
        {
            _hero.Str.Bonus-=StrengthValue;
            _hero.Recalculate();
            StrengthValue=0;
        }
        _hero=hero;
        if(Owner!=null)Owner.ArmorBonus+=armor-ArmorValue;
        ArmorValue=armor;
        int applied=hero==null?0:strength;
        if(hero!=null&&applied!=StrengthValue)
        {
            // +2d8=57d560 reports +1a4 as a removable strength contribution;
            // keep the JASS base-stat view independent of this form bonus.
            hero.Str.Bonus+=applied-StrengthValue;
            hero.Recalculate();
        }
        StrengthValue=applied;
    }
}
