using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityInnerFire（Ainf）：单位目标伤害、护甲与生命回复增益。</summary>


public sealed class RuntimeInnerFireAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float DamageIncreaseFactor { get; private set; }
    public float ArmorBonus { get; private set; }
    public float AutocastRange { get; private set; }
    public float LifeRegeneration { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string InnerFireBuffRawcode { get; private set; }="";
    public void RefreshInnerFireData()
    {
        int level=Math.Max(1,Level);
        DamageIncreaseFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        ArmorBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0);
        AutocastRange=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0));
        LifeRegeneration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration));
        InnerFireBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshInnerFireData();
    public override void OnLevelDown()=>RefreshInnerFireData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>CheckTarget(target,point);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        float range=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(
            Owner.DefaultAcquisitionRange,CastRange,
            Owner.World.ComputerSpellAi(Owner.PlayerId),
            Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        float bestDistance=0;
        float castRadius=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(CastRange,Owner.CollisionSize);
        float castDistance=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(castRadius,castRadius);
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);
        foreach(UnitLegacy unit in RuntimeSpatialUnitQuery.InCastRange(Owner,range))
        {
            if(!(CheckTarget(unit,unit.Pos)
                &&Owner.DistanceTo(unit)<=range
                // 620870: illusions need the live gameplay permission. 3ef390:
                // allied living candidates separately require directional sharing.
                &&(!unit.IsIllusion||(Owner.World.GameplayConfig).IllusionsGetAutocast)
                &&(!Owner.World.AreAllied(Owner,unit)||Owner.World.SharedSpellsQuery(Owner,unit))
                &&WorthAutoCastingOn(unit)
                &&unit.CurrentTarget() is { Alive:true } enemy&&!enemy.Removed
                &&Owner.World.AreEnemies(unit,enemy)
                &&unit.SelectWeapon(enemy) is {} weapon
                &&unit.DistanceTo(enemy)<=weapon.EffectiveRange
                &&!unit.Abilities.OfType<Buff>().Any(buff=>buff is RuntimeInnerFireBuff
                    ||!string.IsNullOrEmpty(InnerFireBuffRawcode)&&buff.Rawcode==InnerFireBuffRawcode)))continue;
            Vec2 candidatePoint=Owner.World.MovementBatch.PredictedObjectPoint(unit);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(candidatePoint.X,candidatePoint.Y));
            // Ainf +45c=1 makes 409ff0 return zero. 3e4890 prefers the
            // farthest candidate within cast range, then the nearest beyond it.
            // Equal distances inside replace; equal distances outside retain.
            bool inside=distance<=castDistance,bestInside=bestDistance<=castDistance;
            if(target!=null&&(inside==bestInside?(inside?distance<bestDistance:distance>=bestDistance):!inside))continue;
            target=unit;bestDistance=distance;
        }
        point=target?.Pos??default;
        return target!=null&&CheckCanUse(target,point);
    }
    bool WorthAutoCastingOn(UnitLegacy unit)
    {
        float ratio=unit.MaxLife==0?0:ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(unit.Life,unit.MaxLife);
        // 620870: >10%; between 10% and 30% only while caster mana is full.
        return ratio>.1f&&(ratio>=.3f||Owner.Mana==Owner.MaxMana);
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        foreach(RuntimeInnerFireBuff old in target.Abilities
                    .OfType<RuntimeInnerFireBuff>().ToArray())
            target.RemoveAbility(old);
        var buff=new RuntimeInnerFireBuff(DamageIncreaseFactor,ArmorBonus,LifeRegeneration)
            {Caster=Owner,SourceAbility=this};
        BuffTypeData data=objects?.GetBuff(InnerFireBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(InnerFireBuffRawcode,data,Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(InnerFireBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=target.IsHero?HeroDuration:NormalDuration;
        buff.Permanent=buff.Duration<=0;
        target.AddAbility(buff);
    }
    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;
}


public sealed class RuntimeInnerFireBuff(
    float damageIncreaseFactor,float armorBonus,float lifeRegeneration) : Buff
{
    float _armor;
    float _regeneration;
    public float DamageIncreaseFactor=>damageIncreaseFactor;
    public override string Name=>ObjectData?.GetString("Bufftip","Inner Fire")??"Inner Fire";
    protected override void OnBuffAdd()
    {
        _armor=armorBonus;_regeneration=lifeRegeneration;
        Owner.ArmorBonus+=_armor;Owner.LifeRegen+=_regeneration;
    }
    protected override void OnBuffRemove()
    {
        Owner.ArmorBonus-=_armor;Owner.LifeRegen-=_regeneration;
        _armor=0;_regeneration=0;
    }
    public void ApplyOutgoingDamage(ref DamageData damage)
    {
        if(damage.IsAttack)damage.DamageMultiplier*=Math.Max(0,1+damageIncreaseFactor);
    }
}
