using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Afzy Frenzy / Absk Berserk：自身限时速度和承伤增益。</summary>


public sealed class RuntimeFrenzyAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool SupportsAutoCast=>(ObjectData?.GetString("code",Rawcode)??Rawcode)
        .Equals("Afzy",StringComparison.OrdinalIgnoreCase);
    public float MoveSpeedFactor { get; private set; }
    public float AttackSpeedFactor { get; private set; }
    public float DamageTakenFactor { get; private set; }
    public float ScaleFactor { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public float TechDurationBonus { get; set; }
    public string FrenzyBuffRawcode { get; private set; }="";

    public void RefreshFrenzyData()
    {
        int level=Math.Max(1,Level);
        bool berserk=ObjectData.GetString("code",Rawcode).Equals("Absk",StringComparison.OrdinalIgnoreCase);
        MoveSpeedFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,berserk?"DataA":"DataB",level,0);
        AttackSpeedFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,berserk?"DataB":"DataA",level,0);
        float damage=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        // 49b1b0 uses the signed branch before multiplying both damage fields.
        DamageTakenFactor=berserk?(damage>=0?damage+1:damage-1):1;
        ScaleFactor=berserk?0:damage;
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        FrenzyBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(FrenzyBuffRawcode.Length>4)FrenzyBuffRawcode=FrenzyBuffRawcode[..4];
    }

    public override void OnLevelUp()=>RefreshFrenzyData();
    public override void OnLevelDown()=>RefreshFrenzyData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=Owner?.Pos??default;
        if(!SupportsAutoCast||Owner?.World==null||!CheckCanUse(null,point)
            ||!Owner.CanAttack||Owner.IsIllusion
                &&!(Owner.World.GameplayConfig).IllusionsGetAutocast
            ||Owner.CurrentTarget() is not { Removed:false } victim
            ||Owner.World.AreAllied(Owner,victim)
            ||IsFrenzyActive())return false;
        // Frenzy +450=4be810 shares Bloodlust's original software-float test.
        float ratio=Owner.MaxLife==0?0:ET.StandalonePathing.Sim.CantPathSearchPoint.NativeDivide(Owner.Life,Owner.MaxLife);
        return ratio>.1f&&(ratio>=.5f||Owner.Mana==Owner.MaxMana);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(SupportsAutoCast)
        {
            RuntimeBloodlustAbility.ApplyBuff(objects,this,Owner,Owner,FrenzyBuffRawcode,
                AttackSpeedFactor,MoveSpeedFactor,ScaleFactor,
                ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(NormalDuration,TechDurationBonus),HeroDuration);
            return;
        }
        bool magical=!ObjectData.GetString("code",Rawcode).Equals("Absk",StringComparison.OrdinalIgnoreCase);
        float duration=Owner.UsesHeroSpellRules?HeroDuration:
            ET.StandalonePathing.Sim.CantPathSearchPoint.NativeAdd(NormalDuration,TechDurationBonus);
        ApplyFrenzyStat(Owner,FrenzyBuffRawcode,MoveSpeedFactor,AttackSpeedFactor,
            DamageTakenFactor,duration,magical);
        var display=new AbilityDisplayBuff(true);
        BuffTypeData data=objects?.GetBuff(FrenzyBuffRawcode);
        if(data!=null)display.BindBuffObjectData(FrenzyBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else display.BindObjectData(FrenzyBuffRawcode,ObjectData,
            Math.Max(1,Level));
        display.Duration=duration;
        display.Permanent=duration<=0;
        Owner.AddAbility(display);
    }

    bool IsFrenzyActive()=>Owner!=null&&War3UnitBridge.FindStatBuffEntry(
        Owner,FrenzyBuffRawcode) is {Magical:true};

    static void ApplyFrenzyStat(UnitLegacy owner,string rawcode,float moveFactor,float attackPct,
        float damageTakenFactor,float duration,bool magical)
        =>War3UnitBridge.ApplyStatBuff(owner,rawcode,owner.MoveSpeedBase*moveFactor,
            attackPct,1f,1f,damageTakenFactor,duration,magical);
}
