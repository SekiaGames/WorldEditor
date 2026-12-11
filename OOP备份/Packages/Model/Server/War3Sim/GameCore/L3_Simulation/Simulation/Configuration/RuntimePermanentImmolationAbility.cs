using System;
using System.Linq;
namespace ET.OpenWC3.Game;

// ANpi: independent caster scan timer and shared BEia victim marker.
// Game.dll 6056a0 -> 61f760; 60e360 decides whether the scan deals damage.


public sealed class RuntimePermanentImmolationAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    const float FirstScanDelay=.01f;
    float _remaining=FirstScanDelay;
    RuntimePermanentImmolationCasterBuff _casterBuff;
    public override bool IsPassive=>true;
    public override bool TickRunsWhilePaused=>true;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float DamagePerInterval { get; private set; }
    public float Interval { get; private set; }
    public TargetFlags AllowedTargets { get; private set; }
    public string CasterBuffRawcode { get; private set; }

    public void RefreshPermanentImmolationData()
    {
        int level=Math.Max(1,Level);
        DamagePerInterval=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,10);
        Interval=RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,1);
        AllowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((AllowedTargets&TargetRules.Shapes)==0)
            AllowedTargets|=TargetFlags.Ground;
        if((AllowedTargets&TargetRules.Relations)==0)
            AllowedTargets|=TargetFlags.Enemy;
        if((AllowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)AllowedTargets|=TargetFlags.Alive;
        if((AllowedTargets&(TargetFlags.Vulnerable|TargetFlags.Invulnerable))==0)AllowedTargets|=TargetFlags.Vulnerable;
        CasterBuffRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level,"BNpi").SplitConfig(',', StringSplitOptions.TrimEntries)[0];
    }
    public override void OnLevelUp()=>RefreshPermanentImmolationData();
    public override void OnLevelDown()=>RefreshPermanentImmolationData();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>false;
    public override void OnAdd(){_remaining=FirstScanDelay;EnsureCasterBuff();}
    public override void OnSpawn()=>EnsureCasterBuff();
    void EnsureCasterBuff()
    {
        if(Owner?.World==null||!Owner.Alive||Owner.Removed||IsDisabled||Level<=0)return;
        if(_casterBuff!=null&&Owner.Abilities.Items.Contains(_casterBuff))return;
        _casterBuff=new RuntimePermanentImmolationCasterBuff{Permanent=true};
        var data=objects?.GetBuff(CasterBuffRawcode);
        if(data!=null)_casterBuff.BindBuffObjectData(CasterBuffRawcode,data,Math.Max(1,Level),Owner,this);
        else _casterBuff.BindBuffObjectData(CasterBuffRawcode,ObjectData,Math.Max(1,Level),Owner,this);
        Owner.AddAbility(_casterBuff);
    }
    void RemoveCasterBuff()
    {
        if(_casterBuff!=null)Owner?.RemoveAbility(_casterBuff);
        _casterBuff=null;
    }
    public override void OnDeath(){RemoveCasterBuff();base.OnDeath();}
    // Native removal cancels the caster timer, leaving independent victim expiry.
    public override void OnRemove()=>RemoveCasterBuff();
    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(Owner?.World==null||!Owner.Alive||Owner.Removed||Level<=0||IsDisabled)
        {RemoveCasterBuff();return;}
        EnsureCasterBuff();
        _remaining-=Math.Max(0,dt);
        while(_remaining<=.000001f)
        {
            // 60e9c0 explicitly blocks hidden casters and Bcyc, not control pause.
            if(!Owner.Hidden&&Owner.GetAbility<RuntimeCycloneBuff>()==null)Scan();
            _remaining+=Math.Max(World.TickSeconds,Interval);
        }
    }
    bool IsLegalTarget(UnitLegacy target)
    {
        if(!target.Alive||target.Removed||target.Hidden||target.State.Sleeping
            ||Vec2.Dist(Owner.Pos,target.Pos)>ConfiguredAreaOfEffect)return false;
        return target.CanBeTargetedBy(Owner,AllowedTargets,ignoreVisibility:true,useHeroSpellRules:true);
    }
    void Scan()
    {
        World world=Owner.World;
        var candidates=world.RentUnitListForAura();
        try
        {
            world.CollectNearbyUnitsInWorldOrder(Owner.Pos,ConfiguredAreaOfEffect,candidates);
            int count=0;
            for(int i=0;i<candidates.Count;i++)
                if(IsLegalTarget(candidates[i]))candidates[count++]=candidates[i];
            candidates.RemoveRange(count,candidates.Count-count);
            world.SortUnitsBySimulationId(candidates);
            foreach(UnitLegacy target in candidates)
            {
                var existing=target.GetAbility<RuntimeImmolationVictimBuff>();
                if(existing is {Permanent:false}&&existing.RemainingSeconds<=0)
                {target.RemoveAbility(existing);existing=null;}
                if(existing!=null)
                {
                    if(!Owner.IsIllusion&&existing.StoredDamage<DamagePerInterval)
                        existing.Refresh(this,Owner,DamagePerInterval,Interval);
                    continue;
                }
                var marker=new RuntimeImmolationVictimBuff();
                marker.BindBuffObjectData("BEia",objects?.GetBuff("BEia")??ObjectData,Math.Max(1,Level),Owner,this);
                marker.Configure(DamagePerInterval,Interval);
                target.AddAbility(marker);
                if(Owner.IsIllusion)continue;
                if(DamagePerInterval<0)target.Heal(-DamagePerInterval);
                else target.TakeDamage(new DamageData{Source=Owner,Amount=DamagePerInterval,
                    AttackType=AttackType.Spells,DamageType=DamageType.Fire});
                // 60e360(共享献祭伤害通知) -> 417f20: 把 "施法者 buff" 的 SpecialArt
                // 挂到受害者身上播一次。BIcf(火焰风衣) 正是
                //   Specialart=Abilities\Spells\NightElf\Immolation\ImmolationDamage.mdl
                //   Specialattach=head
                // (Units\ItemAbilityFunc.txt)；BEia 自身没有任何模型, 所以旧实现
                // 只有掉血没有火光 —— 与 RuntimeImmolationAbility 的同一段保持一致。
                if(_casterBuff!=null)
                    foreach(string art in _casterBuff.SpecialArts)
                        world.AddSpecialEffectTarget(art,target,_casterBuff.SpecialAttachment,
                            lifeSpan:Math.Max(Interval,World.TickSeconds));
            }
        }
        finally{world.ReturnUnitListForAura(candidates);}
    }
}



public sealed class RuntimePermanentImmolationCasterBuff : Buff
{
    public RuntimePermanentImmolationCasterBuff() {_magic=false; _spellStealable=false; }
    public override string Name=>ObjectData?.GetString("Bufftip","Permanent Immolation")??"Permanent Immolation";
    public override bool AutoDispel=>false;
    protected override void OnBuffAdd(){ }
    protected override void OnBuffRemove(){ }
}



public sealed class RuntimeImmolationVictimBuff : Buff
{
    public RuntimeImmolationVictimBuff() {ExpirationRunsWhilePaused=true;_physical=true;_magic=false; _positive=false; }
    public override string Name=>ObjectData?.GetString("Bufftip","Immolation")??"Immolation";
    public float StoredDamage { get; private set; }
    public void Configure(float damage,float interval)
    {
        StoredDamage=damage;
        // Positive intervals <= .01 also reach CBuffTimed's permanent branch.
        Permanent=interval<=.01f;
        Duration=interval>0?Math.Max(0,interval-.01f):0;
    }
    public void Refresh(Ability source,UnitLegacy caster,float damage,float interval)
    {
        float remaining=Permanent?0:RemainingSeconds;
        SourceAbility=source;Caster=caster;Configure(damage,interval);
        // 514320 changes attribution but only extends a positive expiry.
        if(!Permanent)Duration=Math.Max(Duration,remaining);
        RefreshExpiration();
    }
    protected override void OnBuffAdd(){ }
    protected override void OnBuffRemove(){ }
}
