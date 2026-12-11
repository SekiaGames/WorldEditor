using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// Attribute Bonus（Aamk / CAbilityAttributeModSkill）。
/// Game.dll 每次等级变化都会撤销旧三围，再读取当前等级并重新施加：
/// DataA=敏捷、DataB=智力、DataC=力量。
/// </summary>


public sealed class RuntimeAttributeModSkillAbility : Ability
{
        // CAbilityAttributeModSkill::+1c0 (54b3c0) registers its normal
    // button only when DataD is zero; learning registration is independent.
    public bool HidesCommandButton => RuntimeAbilityNumbers.ReadFloat(
        ObjectData,"DataD",Math.Max(1,Level),0)!=0;
    Hero _hero;
    UnitAttributeMods State()=>Owner?.EcsUnit?.GetComponent<UnitAttributeMods>();
    UnitAttributeMods Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitAttributeMods>()??u.AddComponent<UnitAttributeMods>();}return s;}

    public override string Name=>ObjectData?.GetString("Name",
        ObjectData.GetString("EditorName",Rawcode))??Rawcode;
    public int AgilityBonus=>State()?.Agility??0;
    public int IntelligenceBonus=>State()?.Intelligence??0;
    public int StrengthBonus=>State()?.Strength??0;

    public override void OnAdd()=>RefreshAttributeBonus();
    public override void OnSpawn()=>RefreshAttributeBonus();
    public override void OnLevelUp()=>RefreshAttributeBonus();
    public override void OnLevelDown()=>RefreshAttributeBonus();

    public override void OnRemove()
    {
        Apply(0,0,0);
        _hero=null;
    }

    public void RefreshAttributeBonus()
    {
        Hero hero=Owner?.Abilities.Get<Hero>();
        if(hero==null)
        {
            // abilList 在 UnitFactory 中早于 CAbilityHero 装配；OnSpawn 会重试。
            Apply(0,0,0);
            _hero=null;
            return;
        }

        if(_hero!=null&&!ReferenceEquals(_hero,hero))
            Apply(0,0,0);
        _hero=hero;

        int level=Level>0?Level:0;
        int agility=level==0?0:RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0);
        int intelligence=level==0?0:RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataB",level,0);
        int strength=level==0?0:RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataC",level,0);
        Apply(agility,intelligence,strength);
    }

    void Apply(int agility,int intelligence,int strength)
    {
        UnitAttributeMods state=Ensure();
        if(_hero==null)
        {
            if(state!=null){state.Agility=0;state.Intelligence=0;state.Strength=0;}
            return;
        }
        int oldAgility=state?.Agility??0,oldIntelligence=state?.Intelligence??0,oldStrength=state?.Strength??0;
        _hero.Agi.Bonus+=agility-oldAgility;
        _hero.Int.Bonus+=intelligence-oldIntelligence;
        _hero.Str.Bonus+=strength-oldStrength;
        if(state!=null){state.Agility=agility;state.Intelligence=intelligence;state.Strength=strength;}
        _hero.Recalculate();
    }
}
