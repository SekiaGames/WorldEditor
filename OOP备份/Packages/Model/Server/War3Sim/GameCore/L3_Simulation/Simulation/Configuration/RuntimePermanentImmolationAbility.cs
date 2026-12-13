using System;
using System.Linq;
namespace ET.OpenWC3.Game;

// ANpi: independent caster scan timer and shared BEia victim marker.
// Game.dll 6056a0 -> 61f760; 60e360 decides whether the scan deals damage.


public sealed class RuntimePermanentImmolationAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    internal const float FirstScanDelay=.01f;
    internal War3ObjectData Objects=>objects;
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
    public override void OnAdd()=>PermanentImmolationSystem.OnAdd(this);
    public override void OnSpawn()=>PermanentImmolationSystem.EnsureCasterBuff(this);
    public override void OnDeath(){PermanentImmolationSystem.RemoveCasterBuff(this);base.OnDeath();}
    // Native removal cancels the caster timer, leaving independent victim expiry.
    public override void OnRemove()=>PermanentImmolationSystem.RemoveCasterBuff(this);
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
