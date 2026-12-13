using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;



public class RuntimeCarrionSwarmAbility : Ability
{
    internal TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.UnitOrPoint;
    protected override bool SpawnSpecialArtsOnCast=>false;
    public float DamagePerTarget { get; private set; }
    public float MaximumTotalDamage { get; private set; }
    public float WaveDistance { get; private set; }
    public float FinalArea { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshCarrionSwarmData()
    {
        int level=Math.Max(1,Level);
        DamagePerTarget=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        MaximumTotalDamage=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        WaveDistance=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0);
        FinalArea=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,ConfiguredAreaOfEffect));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));

        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
            _allowedTargets|=TargetFlags.Alive;
        if((_allowedTargets&(TargetFlags.Vulnerable
                |TargetFlags.Invulnerable))==0)
            _allowedTargets|=TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshCarrionSwarmData();
    public override void OnLevelDown()=>RefreshCarrionSwarmData();

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target==null||target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>CarrionSwarmAbilitySystem.OnEffect(this,target,point);


    public string LogTagName { get; init; } = "carrion-swarm";
    public bool AppliesOnZeroDamage { get; protected set; }
    // CMissileCarrionSwarm +0C -> 500560 -> 508540 shares the remaining
    // budget across this search and debits actual life lost, including overkill.
    // Derived fire/frost missiles have separate native implementations.
    public bool SharedLifeBudget { get; init; }
    public bool CarvesGround { get; init; }
    // 4EB170 constructs the native packet with damage mask 0x8000 (Sonic).
    public DamageType WaveDamageType { get; internal set; } = DamageType.Magic;
    public RuntimeCarrionSwarmAbility()
    {
        if(GetType()==typeof(RuntimeCarrionSwarmAbility))
        {
            WaveDamageType=DamageType.Sonic;
            SharedLifeBudget=true;
        }
    }
    // Shared 4FAEE0 copies DataA into the missile; never reread a live
    // ability level when a previously released wave reaches its victim.
    public Func<UnitLegacy,float> CaptureBaseWaveDamage()
    {
        float damage=DamagePerTarget;
        return _=>damage;
    }

    /// <summary>
    /// 随波前推进的地面变形钩子（每帧扫掠区间都会调用一次）。
    /// 基类为空实现 —— 尸虫群不该在地面留痕；只有冲击波(AOsh) 覆写。
    /// </summary>
    /// <param name="fromDistance">本帧波前推进到的起始距离（沿方向轴）。</param>
    /// <param name="toDistance">本帧波前推进到的结束距离。</param>
    /// <param name="totalDistance">整道波的总长度。</param>
    internal void SpawnCarrionSwarmSpecialArt(string art,UnitLegacy unit)=>SpawnAttachedArt(art,unit,SpecialAttachments,ObjectDataArtLifeSpan);
    public void CarveGround(World world,Vec2 origin,Vec2 direction,
        float fromDistance,float toDistance)
    {
        float radius=MathF.Max(0,ConfiguredAreaOfEffect);
        if(radius<=0)return;
        float travelled=(fromDistance+toDistance)*.5f;
        if(travelled<0f)travelled=0f;
        TerrainDeformationTrigger.Crater(world,origin+direction*travelled,radius);
    }

    internal static float Projection(Vec2 origin,Vec2 direction,Vec2 point)
    {
        Vec2 offset=point-origin;
        return offset.X*direction.X+offset.Y*direction.Y;
    }

    internal static float AreaAt(float projection,float distance,
        float initialArea,float finalArea)
    {
        float progress=distance<=.001f?1f:
            Math.Clamp(projection/distance,0f,1f);
        return initialArea+(finalArea-initialArea)*progress;
    }
}
