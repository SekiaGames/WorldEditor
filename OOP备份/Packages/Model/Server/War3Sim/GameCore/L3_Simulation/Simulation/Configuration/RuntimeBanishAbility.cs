using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityBanish（AHbn）：目标进入虚无并受到 DataA 移速减益。</summary>


public sealed class RuntimeBanishAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string BanishBuffRawcode { get; private set; }="";

    public void RefreshBanishData()
    {
        int level=Math.Max(1,Level);
        MoveSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        AttackSpeedReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        BanishBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(BanishBuffRawcode.Length>4)BanishBuffRawcode=BanishBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        // Stock AHbn has no relation filter: allied/self rescue casts are
        // legal. Preserve any explicit filter in custom object data.
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshBanishData();
    public override void OnLevelDown()=>RefreshBanishData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target?.Alive==true&&!target.Removed&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        bool heroDuration=target.UsesHeroSpellRules
            ||target.TypeLevel>5&&objects?.Get(target.TypeId)?.GetString("race")=="creeps";
        float duration=heroDuration?HeroDuration:NormalDuration;
        var existing=target.GetAbility<RuntimeBanishBuff>();
        if(existing!=null)
        {
            existing.Refresh(duration,MoveSpeedReduction,AttackSpeedReduction,Owner,this);
            return;
        }
        var buff=new RuntimeBanishBuff(MoveSpeedReduction,AttackSpeedReduction)
            {Caster=Owner,SourceAbility=this};
        BuffTypeData data=objects?.GetBuff(BanishBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(BanishBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(BanishBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=duration;
        buff.Permanent=buff.Duration<=0;
        target.AddAbility(buff);
    }
}


public sealed class RuntimeBanishBuff : Buff
{
    float _moveSpeedReduction;
    float _attackSpeedReduction;
    public RuntimeBanishBuff(
    float moveSpeedReduction,float attackSpeedReduction) { _moveSpeedReduction=moveSpeedReduction; _attackSpeedReduction=attackSpeedReduction; _spellStealable=false; }

    float _appliedMove;
    float _appliedAttack;
    int _casterPlayer=-1;
    int _casterTeam=-1;
    // CBuffBanish +330=49f660 checks the dispeller's directional relations.
    public bool CanAutoDispelByCaster(UnitLegacy caster)=>caster?.World!=null&&Owner!=null
        &&(caster.World.SharedSpellsQuery(caster,Owner)&&!Positive
            ||caster.World.AreEnemies(caster,Owner)&&Positive);
    // Native 5CCBD0 / 4BF180 query target-owner alliance toward the
    // stored caster player; the polarity changes with runtime alliances.
    public override bool Positive=>_casterPlayer>=0&&Owner!=null
        &&(Owner.World?.PlayerAllianceQuery(Owner.PlayerId,_casterPlayer)
            ??(Caster?.PlayerId==_casterPlayer
                ?Owner.World?.AreAllied(Owner,Caster)==true:Owner.Team==_casterTeam));
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Banish")??"Banish";
    public float AttackSpeedReduction=>_attackSpeedReduction;

    public void Refresh(float duration,float moveReduction,float attackReduction,UnitLegacy caster,Ability source)
    {
        // 5D53A0 -> 514840 -> 514320: retain the object and only
        // extend the timer, but replace the movement/attack modifiers.
        if(duration<=0)
        {
            Permanent=true;Duration=0;RefreshExpiration();
        }
        else if(Permanent||duration>RemainingSeconds)
        {
            // 043900 returns zero for a stopped timer. A positive refresh
            // restarts it, rather than treating permanence as infinite time.
            Permanent=false;
            Duration=duration;RefreshExpiration();
        }
        Owner.SpeedBonus+=_appliedMove;
        Owner.AttackSpeedBonusPct+=_appliedAttack;
        _moveSpeedReduction=moveReduction;_attackSpeedReduction=attackReduction;
        _appliedMove=Owner.MoveSpeedBase*moveReduction;_appliedAttack=attackReduction;
        Owner.SpeedBonus-=_appliedMove;Owner.AttackSpeedBonusPct-=_appliedAttack;
        Caster=caster;SourceAbility=source;
        CaptureCasterPlayer();
    }

    void CaptureCasterPlayer()
    {
        _casterPlayer=Caster?.PlayerId??-1;
        _casterTeam=Caster?.Team??-1;
    }

    protected override void OnBuffAdd()
    {
        CaptureCasterPlayer();
        _appliedMove=Owner.MoveSpeedBase*_moveSpeedReduction;
        _appliedAttack=_attackSpeedReduction;
        Owner.SpeedBonus-=_appliedMove;
        Owner.AttackSpeedBonusPct-=_appliedAttack;
        Owner.State.Add(StateModType.Ethereal);
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus+=_appliedMove;
        Owner.AttackSpeedBonusPct+=_appliedAttack;
        _appliedMove=0;
        _appliedAttack=0;
        Owner.State.Remove(StateModType.Ethereal);
    }
}
