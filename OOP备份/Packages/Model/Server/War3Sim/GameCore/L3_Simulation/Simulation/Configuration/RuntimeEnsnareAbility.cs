using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Ensnare（Aens）：单位目标弹道命中后定身，并把空中单位降低到指定高度。</summary>


public sealed class RuntimeEnsnareAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeEnsnareAbility(War3ObjectData objects) { this.objects = objects;  }
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>(ObjectData?.GetString("code",Rawcode)??Rawcode)
        .Equals("Aweb",StringComparison.OrdinalIgnoreCase);
    public float AirUnitLowerDuration { get; private set; }
    public float AirUnitHeight { get; private set; }
    public float MeleeRange { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string AirBuffRawcode { get; private set; }="";
    public string GroundBuffRawcode { get; private set; }="";

    public void RefreshEnsnareData()
    {
        int level=Math.Max(1,Level);
        AirUnitLowerDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        AirUnitHeight=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        MeleeRange=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        var buffs=RuntimeAbilityNumbers.ReadString(
                ObjectData,"BuffID",level).SplitConfig(',',
                StringSplitOptions.RemoveEmptyEntries
                |StringSplitOptions.TrimEntries);
        AirBuffRawcode=Normalize(buffs.ElementAtOrDefault(0));
        GroundBuffRawcode=Normalize(buffs.ElementAtOrDefault(1)
            ??AirBuffRawcode);
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshEnsnareData();
    public override void OnLevelDown()=>RefreshEnsnareData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&NativeSpellTargetRules.Matches(ToSpellTargetSnapshot(),target)&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)
            return false;
        return SupportsAutoCast&&TryAcquireWebTarget(out target,out point);
    }
    // Aens has a plain targeted-spell command. Retain the existing host AI
    // policy through a separate computer entry, never the player scheduler.
    public bool HasWebAutoCastBlocker(UnitLegacy candidate)=>candidate.Abilities.Any(a=>a.BlocksWebAutoCast);
    bool TryAcquireWebTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        float radius=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(
            Owner.DefaultAcquisitionRange,CastRange,
            Owner.World.ComputerSpellAi(Owner.PlayerId),
            Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);float best=0;
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.InCastRange(Owner,radius))
        {
            if(!CheckTarget(candidate,candidate.Pos)||HasWebAutoCastBlocker(candidate)
                ||Owner.DistanceTo(candidate)>radius)continue;
            Vec2 pos=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(pos.X,pos.Y));
            if(target!=null&&distance>=best)continue;
            target=candidate;best=distance;
        }
        point=target?.Pos??default;
        return target!=null&&CheckCanUse(target,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||target?.Alive!=true)return;
        if(!string.IsNullOrWhiteSpace(MissileArt)&&MissileSpeed>0)
            War3AbilityMissileOps.Create(Owner.World, Owner,target,
                MissileArt,MissileSpeed,MissileArc,
                (_,impact)=>ApplyEnsnare(impact),homing:MissileHoming);
        else ApplyEnsnare(target);
    }

    void ApplyEnsnare(UnitLegacy target)
    {
        if(target?.Alive!=true)return;
        bool airborne=target.MovementType==MovementType.Fly;
        string rawcode=airborne?AirBuffRawcode:GroundBuffRawcode;
        foreach(RuntimeEnsnareBuff existing in target.Abilities
                    .OfType<RuntimeEnsnareBuff>().ToArray())
            target.RemoveAbility(existing);
        // ★ D-20: 物编 Aens DataA=0.6 是"被网空军在 0.6s 内落到 DataB 高度"的
        //   **过渡时长**。旧实现把它读进来却从不使用, FlyHeight 直接 snap 到
        //   DataB(200) —— 空中单位瞬间砸地, 观感与原版不符。现按 0.6s 渐降,
        //   期间保持悬空, 到时落到目标高度。
        var buff=new RuntimeEnsnareBuff(airborne?AirUnitHeight:-1,
            airborne?AirUnitLowerDuration:0f,
            (ObjectData?.GetString("code",Rawcode)??Rawcode).Equals("Aweb",StringComparison.OrdinalIgnoreCase)
                ?Owner.World.GameplayConfig.WebIsMagic:Owner.World.GameplayConfig.EnsnareIsMagic,
            MeleeRange);
        BuffTypeData data=objects?.GetBuff(rawcode);
        if(data!=null)buff.BindBuffObjectData(rawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(rawcode,ObjectData,Math.Max(1,Level));
        buff.Owner=target;
        buff.ApplyDuration(NormalDuration,HeroDuration);
        target.AddAbility(buff);
    }

    static string Normalize(string rawcode)=>string.IsNullOrWhiteSpace(rawcode)
        ||rawcode=="-"?"":rawcode.Length>4?rawcode[..4]:rawcode;
}

/// <summary>
/// Ensnare 束缚：定身(禁移动)，并把空中单位在 DataA 秒内降到 DataB 高度。
/// ★ D-20: 旧实现把 FlyHeight 直接 snap 到 DataB —— 原版是**渐降过渡**
///   (物编 Aens DataA=0.6 / DataB=200), 空中单位被网后 0.6s 才落到 200 高。
/// </summary>

public sealed class RuntimeEnsnareBuff : Buff

{
    readonly float _airUnitHeight;
    readonly float _lowerDuration;
    readonly bool _magical;
    readonly float _meleeRange;
    public RuntimeEnsnareBuff(
    float airUnitHeight,float lowerDuration=0f,bool magical=false,float meleeRange=0f) { _airUnitHeight=airUnitHeight; _lowerDuration=lowerDuration; _magical=magical; _meleeRange=meleeRange; _magic=magical; _physical=!magical; _spellStealable=false; }

    readonly List<(int Index,float Amount)> _rangeAdjustments=new();
    float _oldHeight;
    bool _lowered;
    float _lowerRemaining;
    float _lowerFrom;
    public override bool BlocksWebAutoCast=>true;
    public override bool AutoDispel=>Magic; // +330 calls the configured +1d8.
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Ensnare")??"Ensnare";
    protected override void OnBuffAdd()
    {
        Owner.AddState(StateModType.Snare);
        // Game.dll 5d2950: each eligible weapon gets only the missing range;
        // 5bbab0 removes that increment, preserving unrelated range changes.
        for(int index=0;index<Owner.WeaponList.Count;index++)
        {
            ref Weapon weapon=ref Owner.WeaponAt(index);
            if(weapon.WeaponType!=WeaponType.Melee||weapon.EnsnareRangeExcluded)continue;
            float amount=_meleeRange-weapon.EffectiveRange;
            if(amount<=0)continue;
            weapon.Range+=amount;
            _rangeAdjustments.Add((index,amount));
        }
        if(_airUnitHeight>=0&&Owner.MovementType==MovementType.Fly)
        {
            _oldHeight=Owner.FlyHeight;
            _lowered=true;
            if(_lowerDuration>0)
            {
                // 渐降: 保持原高度, 在 lowerDuration 内插值到 airUnitHeight。
                _lowerRemaining=_lowerDuration;
                _lowerFrom=_oldHeight;
            }
            else
            {
                Owner.FlyHeight=_airUnitHeight;
            }
        }
    }
    public override void OnTick(float dt)
    {
        if(_lowered&&_lowerRemaining>0)
        {
            _lowerRemaining-=Math.Max(0,dt);
            float total=Math.Max(World.TickSeconds,_lowerDuration);
            float ratio=Math.Clamp(1-_lowerRemaining/total,0,1);
            Owner.FlyHeight=_lowerFrom+(_airUnitHeight-_lowerFrom)*ratio;
            if(_lowerRemaining<=0)Owner.FlyHeight=_airUnitHeight;
        }
        base.OnTick(dt);
    }
    protected override void OnBuffRemove()
    {
        Owner.RemoveState(StateModType.Snare);
        foreach(var adjustment in _rangeAdjustments)
            Owner.WeaponAt(adjustment.Index).Range-=adjustment.Amount;
        _rangeAdjustments.Clear();
        if(_lowered)Owner.FlyHeight=_oldHeight;
        _lowered=false;
    }
}
