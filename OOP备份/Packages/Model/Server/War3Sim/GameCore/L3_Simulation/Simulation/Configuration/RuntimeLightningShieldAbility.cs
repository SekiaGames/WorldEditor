namespace ET.OpenWC3.Game;

/// <summary>Alsh: a periodic ground area spell attached to a target unit.</summary>


public sealed class RuntimeLightningShieldAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target?.Alive==true&&!target.Removed&&CheckConfiguredTarget(target);
    public bool TryAcquireComputerTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;World world=Owner?.World;
        if(world==null||Level<=0||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        var carriers=world.RentUnitListForAura();
        var neighbors=world.RentUnitListForAura();
        try
        {
            // DistanceTo includes both collision radii.
            float range=CastRange+Owner.CollisionSize+world.MaximumCollisionRadiusForQuery();
            world.CollectNearbyUnitsInWorldOrder(Owner.Pos,range,carriers);
            int bestScore=0;float bestDistance=float.PositiveInfinity;
            foreach(UnitLegacy carrier in carriers)
            {
                if(Owner.DistanceTo(carrier)>CastRange
                    ||War3UnitBridge.FindLightningShield(carrier)!=null
                    ||!CheckCanUse(carrier,carrier.Pos))continue;
                neighbors.Clear();
                world.CollectNearbyUnits(carrier.Pos,ConfiguredAreaOfEffect,neighbors);
                int score=0;
                foreach(UnitLegacy unit in neighbors)
                    if(unit!=carrier&&unit.Alive&&!unit.Removed&&unit.MovementType!=MovementType.Fly
                        &&!unit.Invulnerable&&!unit.MagicImmune
                        &&Vec2.Dist(unit.Pos,carrier.Pos)<=ConfiguredAreaOfEffect)
                        score+=world.AreEnemies(Owner,unit)?1:-1;
                if(score<=0)continue;
                float distance=Owner.DistanceTo(carrier);
                if(target==null||score>bestScore||score==bestScore
                    &&(distance<bestDistance||distance==bestDistance&&carrier.SimulationId<target.SimulationId))
                {target=carrier;bestScore=score;bestDistance=distance;}
            }
        }
        finally
        {world.ReturnUnitListForAura(neighbors);world.ReturnUnitListForAura(carriers);}
        point=target?.Pos??default;return target!=null;
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        float duration=target.UsesHeroSpellRules
            ?GetLevelFloat("HeroDur",fallback:GetLevelFloat("Dur"))
            :GetLevelFloat("Dur");
        bool positive=Owner==null||target.World?.AreAllied(Owner,target)!=false;
        War3UnitBridge.ApplyLightningShield(target,GetLevelFloat("DataA"),
            ConfiguredAreaOfEffect,duration,Owner?.SimulationId??0,positive);
        var display=new AbilityDisplayBuff(positive);
        display.BindObjectData("Blsh",ObjectData,System.Math.Max(1,Level));
        display.Duration=duration;display.Permanent=duration<=0;
        target.AddAbility(display);
    }
}

/// <summary>Blsa: native .49-second marker prevents overlapping shield pulses.</summary>


public sealed class RuntimeLightningShieldAoeBuff : Buff
{
    public RuntimeLightningShieldAoeBuff() {_magic=false; _positive=false; }
    public override string Name=>ObjectData?.GetString("Bufftip","Lightning Shield")??"Lightning Shield";
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd(){}
    protected override void OnBuffRemove(){}
}
