using System;
using System.Linq;
using ET.OpenWC3.War3Formats.Jass;

namespace ET.OpenWC3;



public sealed class Hero : Ability
{
    internal void ApplyOnAdd()=>ET.OpenWC3.Game.HeroAbilityStateSystem.ApplyOnAdd(this);

    internal void ApplyOnSpawn()=>ET.OpenWC3.Game.HeroAbilityStateSystem.ApplyOnSpawn(this);

    public Hero() { _intrinsicMorphPersistence = true; }
    private ref HeroProgression Live
    {
        get
        {
            UnitHeroAbilityState state = ET.OpenWC3.Game.HeroAbilityStateSystem.Ensure(this);
            return ref (state != null ? ref state.Progression : ref _unattached.HeroProgression);
        }
    }
    public ref HeroStat Str => ref Live.Str;
    public ref HeroStat Agi => ref Live.Agi;
    public ref HeroStat Int => ref Live.Int;
    public PrimaryAttr Primary { get => Live.Primary; set => Live.Primary = value; }
    public int HeroLevel { get => Live.HeroLevel; set => Live.HeroLevel = value; }
    public int Xp { get => Live.Xp; set => Live.Xp = value; }
    public int SkillPoints { get => Live.SkillPoints; set => Live.SkillPoints = value; }   // 技能点 (初始1, 每升级+1)
    public int MaximumLevel=>Owner?.World?.GameplayConfigOrNull?.MaxHeroLevel
        ??War3GameplayConfig.Default.MaxHeroLevel;
    public bool XpSuspended { get => Live.XpSuspended; set => Live.XpSuspended = value; }
    public bool AwaitingRevive { get => Live.AwaitingRevive; set => Live.AwaitingRevive = value; }
    public bool Reviving { get => Live.Reviving; set => Live.Reviving = value; }
    bool ReviveStartNotified
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.ReviveStartNotified(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetReviveStartNotified(this, value);
    }
    float CachedHp
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedHp(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedHp(this, value);
    }
    float CachedMp
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedMp(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedMp(this, value);
    }
    float CachedArmor
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedArmor(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedArmor(this, value);
    }
    float CachedDamage
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedDamage(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedDamage(this, value);
    }
    float CachedAttackSpeed
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedAttackSpeed(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedAttackSpeed(this, value);
    }
    float CachedLifeRegen
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedLifeRegen(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedLifeRegen(this, value);
    }
    float CachedManaRegen
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedManaRegen(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedManaRegen(this, value);
    }
    internal float CachedMoveSpeed
    {
        get => ET.OpenWC3.Game.HeroAbilityStateSystem.CachedMoveSpeed(this);
        set => ET.OpenWC3.Game.HeroAbilityStateSystem.SetCachedMoveSpeed(this, value);
    }
    public float ReviveLifeFactor => (Owner?.World?.GameplayConfig ?? War3GameplayConfig.Default).HeroReviveLifeFactor;
    public UnitLegacy Altar { get => Live.Altar; set => Live.Altar = value; }            // 所属祭坛(复活点); 无则原地复活

    public float PrimaryAttackDamageBonus=>CachedDamage;
    public float MovementSpeedBonus=>CachedMoveSpeed;

    public Hero(PrimaryAttr primary, HeroStat str, HeroStat agi, HeroStat @int)
    { Primary = primary; Str = str; Agi = agi; Int = @int; }

    public void BeginAwaitRevive()=>ET.OpenWC3.Game.HeroAbilityStateSystem.BeginAwaitRevive(this);

    public bool StartRevive(UnitLegacy altar,bool notifyStarted=true)=>ET.OpenWC3.Game.HeroAbilityStateSystem.StartRevive(this,altar,notifyStarted);

    public void NotifyReviveStarted()=>ET.OpenWC3.Game.HeroAbilityStateSystem.NotifyReviveStarted(this);

    public void CancelRevive()=>ET.OpenWC3.Game.HeroAbilityStateSystem.CancelRevive(this);

    public bool CompleteRevive(bool awaken=false)=>ET.OpenWC3.Game.HeroAbilityStateSystem.CompleteRevive(this,awaken);

    public bool ForceRevive(Vec2 position,bool showEffects)=>ET.OpenWC3.Game.HeroAbilityStateSystem.ForceRevive(this,position,showEffects);

    internal void ApplyAttributeBonus(int strength, int agility, int intelligence)=>ET.OpenWC3.Game.HeroAbilityStateSystem.ApplyAttributeBonus(this,strength,agility,intelligence);

    public void Recalculate()=>ET.OpenWC3.Game.HeroAbilityStateSystem.Recalculate(this);

    public void AddXp(int xp, bool suppressVisual = false)=>ET.OpenWC3.Game.HeroAbilityStateSystem.AddXp(this,xp,suppressVisual);

    public void AddScriptXp(int xp,bool suppressVisual=false)=>ET.OpenWC3.Game.HeroAbilityStateSystem.AddScriptXp(this,xp,suppressVisual);

    public void AddKillExperience(float share, bool neutralOwner)=>ET.OpenWC3.Game.HeroAbilityStateSystem.AddKillExperience(this,share,neutralOwner);

    public int RemainingSkillCapacity()=>ET.OpenWC3.Game.HeroAbilityStateSystem.RemainingSkillCapacity(this);

    public void ApplyHeroExperienceDelta(int delta,bool suppressVisual=false)=>ET.OpenWC3.Game.HeroAbilityStateSystem.ApplyHeroExperienceDelta(this,delta,suppressVisual);

    public bool ModifySkillPoints(int delta)=>ET.OpenWC3.Game.HeroAbilityStateSystem.ModifySkillPoints(this,delta);

    public bool LearnSkill(Ability ab)=>ET.OpenWC3.Game.HeroAbilityStateSystem.LearnSkill(this,ab);

    public bool CanLearnSkill(Ability ab)=>ET.OpenWC3.Game.HeroAbilityStateSystem.CanLearnSkill(this,ab);
}
