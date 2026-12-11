﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityHealingWard（Ahwd）：在目标点创建 UnitID 治疗守卫。</summary>


public sealed class RuntimeHealingWardAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public string WardUnitRawcode { get; private set; }="";
    public string TimedLifeBuffRawcode { get; private set; }="";
    public float WardDuration { get; private set; }
    public UnitLegacy LastCreatedWard { get; private set; }

    public void RefreshHealingWardData()
    {
        int level=Math.Max(1,Level);
        WardUnitRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(WardUnitRawcode.Length>4)WardUnitRawcode=WardUnitRawcode[..4];
        // Preserve the authored ward lifetime buff; aura Boar belongs to Aoar.
        TimedLifeBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(TimedLifeBuffRawcode.Length>4)
            TimedLifeBuffRawcode=TimedLifeBuffRawcode[..4];
        WardDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
    }

    public override void OnLevelUp()=>RefreshHealingWardData();
    public override void OnLevelDown()=>RefreshHealingWardData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public bool TryAcquireComputerPoint(out Vec2 point)
    {
        point=Owner?.Pos??default;
        var world=Owner?.World;
        if(world==null||!CheckCanUse(null,point))return false;
        var wardData=objects.Get(WardUnitRawcode);
        if(wardData==null)return false;
        foreach(string id in wardData.GetString("abilList","").SplitConfig(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            var data=objects.GetAbility(id);
            if(!RuntimeAbilityNumbers.ResolveBaseCode(data).Equals("Aoar",StringComparison.OrdinalIgnoreCase))continue;
            float radius=RuntimeAbilityNumbers.ReadFloat(data,"Area",1,0);
            var targets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(data,1));
            var nearby=world.RentUnitListForAura();
            try
            {
                world.CollectNearbyUnits(Owner.Pos,radius,nearby);
                bool threat=false,injured=false;
                foreach(UnitLegacy unit in nearby)
                {
                    if(!unit.Alive||unit.Removed||unit.Hidden||Vec2.Dist(Owner.Pos,unit.Pos)>radius)continue;
                    if(world.AreEnemies(Owner,unit))threat=true;
                    if(world.AreAllied(Owner,unit)&&unit.MaxLife>0&&unit.Life/unit.MaxLife<=.8f
                        &&unit.CanBeTargetedBy(Owner,targets,useHeroSpellRules:true)
                        &&unit.GetAbility<RuntimeLifeRegenerationAuraBuff>()==null)injured=true;
                }
                if(threat&&injured)return true;
            }
            finally{world.ReturnUnitListForAura(nearby);}
        }
        return false;
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        LastCreatedWard=RuntimeAbilityFactory.SpawnSummoned(
            objects,Owner,WardUnitRawcode,point,WardDuration,
            TimedLifeBuffRawcode,facing:RuntimeAbilityFactory.WardCreationFacing(Owner?.World),resolveCreationPlacement:true);
    }
}
