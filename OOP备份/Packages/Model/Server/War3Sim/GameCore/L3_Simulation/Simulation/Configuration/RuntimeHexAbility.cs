using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityHex（AOhx）：保留移动、禁攻禁法并应用变形 Buff 表现。</summary>


public sealed class RuntimeHexAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumTargetLevel { get; private set; }
    public float HexMoveSpeed { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string HexBuffRawcode { get; private set; }="";
    /// <summary>
    /// 全部形态的诊断清单；实际施法按目标移动类别选择其中一组。
    /// </summary>
    List<string> _transformationPool=[];
    /// <summary>最近一次实际应用的变形形态 rawcode(空=未变形)。</summary>
    public string TransformationTypeId { get; private set; }="";

    public void RefreshHexData()
    {
        int level=Math.Max(1,Level);
        // DataA is a target-level cap, not movement speed. Classic Hex uses 100.
        MaximumTargetLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataA",level,0));
        HexMoveSpeed=100;
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        HexBuffRawcode=BuffRawcodes.FirstOrDefault()??"BOhx";
        TransformationTypeId="";
        _transformationPool.Clear();
        _transformationPool.AddRange(
            CollectTransformationPool(objects,ObjectData,level));
        string targetRules=RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level);
        _allowedTargets=RuntimeConfigCache.ReadTargets(targetRules);
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Structure;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshHexData();
    public override void OnLevelDown()=>RefreshHexData();
    public override bool CheckConfiguredTarget(UnitLegacy target)=>
        target==null||NativeSpellTargetRules.Matches(this,target)&&CanTargetUsingRules(target,Owner,_allowedTargets);
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&!target.Removed&&NativeSpellTargetRules.Matches(this,target)&&!target.State.Is(StateModType.MorphImmune)
            &&(MaximumTargetLevel==0||objects?.Get(target.TypeId)?.GetString("race")!="creeps"
                ||target.TypeLevel<=MaximumTargetLevel)
            &&CanTargetUsingRules(target,Owner,_allowedTargets);
    internal static bool CanTargetUsingRules(UnitLegacy target,UnitLegacy source,
        TargetFlags rules,bool ignoreVisibility=false)
        =>target?.CanBeTargetedBy(source,rules,ignoreVisibility:ignoreVisibility,
            useHeroSpellRules:true)==true;

    public IReadOnlyList<string> GetTransformationPool(UnitLegacy target)
    {
        // Original 61d540 / 626670: fly=2, float=16, amphibious=32.
        string field=target.MovementType switch
        {
            MovementType.Fly=>"DataC",MovementType.Float=>"DataE",
            MovementType.Amphibious=>"DataD",_=>"DataB"
        };
        string configured=RuntimeAbilityNumbers.ReadString(ObjectData,field,Math.Max(1,Level));
        if(!string.IsNullOrEmpty(configured))
            return CollectTransformationPool(objects,ObjectData,Math.Max(1,Level),field);
        string fallback=field switch {"DataC"=>"nshf","DataD"=>"nsha","DataE"=>"nshw",_=>"nshe"};
        return objects?.Get(fallback)!=null?[fallback]:[];
    }
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        float duration=target.UsesHeroSpellRules?HeroDuration:NormalDuration;
        var existing=target.GetAbility<RuntimeHexBuff>();
        if(existing!=null)
        {
            // CBuffHex +350 = 514320: change caster, retain shape and only extend.
            // 514320 calls 515320 before comparing the active timer.
            // An empty context ID retains the current identity, not the default.
            string rawcode=BuffRawcodes.FirstOrDefault()??existing.Rawcode;
            if(string.IsNullOrEmpty(rawcode))rawcode="BOhx";
            float activeDuration=existing.Duration;
            existing.BindBuffObjectData(rawcode,objects?.GetBuff(rawcode),
                Math.Max(1,Level),Owner,this);
            existing.SetLevel(Math.Max(1,Level),Math.Max(1,MaxLevel));
            existing.SetSourceDurations(NormalDuration,HeroDuration);
            existing.SetSourceTargetRules(_allowedTargets);
            existing.Duration=activeDuration;
            existing.RefreshHexDuration(duration);
            TransformationTypeId=target.SkinTypeId;
            return;
        }
        IReadOnlyList<string> pick=GetTransformationPool(target);
        string transformationType=pick.Count==0?""
            :pick.Count==1?pick[0]
            :pick[Owner?.World?.Rng.Next(pick.Count)??0];
        TransformationTypeId=transformationType;
        var buff=new RuntimeHexBuff(HexMoveSpeed,transformationType,objects?.Get(transformationType));
        buff.BindBuffObjectData(HexBuffRawcode,objects?.GetBuff(HexBuffRawcode),
            Math.Max(1,Level),Owner,this);
        buff.SetLevel(Math.Max(1,Level),Math.Max(1,MaxLevel));
        buff.SetSourceDurations(NormalDuration,HeroDuration);
        buff.SetSourceTargetRules(_allowedTargets);
        // 61ff70 schedules initial zero-duration Hex for 0.01 seconds.
        // Recasting with zero uses 514320's separate permanent refresh rule.
        if(duration==0)duration=.01f;
        buff.ApplyDuration(duration,duration);
        target.AddAbility(buff);
    }

    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)||value=="-"
        ?"":value.Length>4?value[..4]:value;

    /// <summary>
    /// 只保留单位表中存在的候选；无字段参数时返回全部组供诊断。
    /// </summary>
    static List<string> CollectTransformationPool(War3ObjectData objects,
        IRuntimeObjectData data,int level,params string[] fields)
    {
        List<string> pool=[];
        foreach(string field in fields.Length==0?new[] { "DataB", "DataC", "DataD", "DataE" }:fields)
            foreach(string rawcode in (RuntimeAbilityNumbers.ReadString(data,field,level)??"")
                        .SplitConfig(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            {
                string normalized=Normalize(rawcode);
                if(normalized.Length==4&&objects?.Get(normalized)!=null
                    &&!pool.Contains(normalized))pool.Add(normalized);
            }
        return pool;
    }
}


public sealed class RuntimeHexBuff
    :Buff,IMovementSpeedLimits
{
    float _moveSpeed;
    string _transformationTypeId;
    UnitTypeData _movementForm;
    public RuntimeHexBuff(float moveSpeed,string transformationTypeId="",UnitTypeData movementForm=null) { _moveSpeed=moveSpeed; _transformationTypeId=transformationTypeId; _movementForm=movementForm; _positive=false; }

    public override bool ShowsDurationBar=>true;
    public override bool IsPolymorphEffect=>true;
    public float MinimumMovementSpeed=>_movementForm?.GetFloat("minSpd",0)??0;
    public float MaximumMovementSpeed=>_movementForm?.GetFloat("maxSpd",0)??0;
    float _appliedSpeed;
    string _previousSkinTypeId="";
    string _appliedSkinTypeId="";
    float _sourceNormalDuration;
    float _sourceHeroDuration;
    public TargetFlags SourceTargetRules { get; private set; }=
        TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    public override string Name=>ObjectData?.GetString("Bufftip","Hex")??"Hex";
    // Native 3fa750 -> context[1] -> 515320 stores the current level's mask.
    // Recasts replace it; later source-object edits do not affect this Buff.
    public void SetSourceTargetRules(TargetFlags rules)=>SourceTargetRules=rules;
    public void SetSourceDurations(float normal,float hero)
    {
        _sourceNormalDuration=normal;
        _sourceHeroDuration=hero;
    }
    public void TransferHexTo(UnitLegacy recipient)
    {
        // 5dba90 rebuilds source context and applies Hex to the recipient.
        // 3cdc00 retains configured normal/hero durations; a zero normal
        // context instead uses the timer's elapsed + remaining duration.
        float fallback=Permanent?0:Duration;
        float normal=_sourceNormalDuration==0?fallback:_sourceNormalDuration;
        float hero=_sourceNormalDuration==0?fallback:_sourceHeroDuration;
        float duration=recipient.UsesHeroSpellRules?hero:normal;
        var existing=recipient.GetAbility<RuntimeHexBuff>();
        if(existing!=null)
        {
            float activeDuration=existing.Duration;
            existing.BindBuffObjectData(Rawcode,ObjectData,Level,Caster,SourceAbility);
            existing.CopyInstalledSourceContext(this);
            existing.SetLevel(Level,Math.Max(Level,MaxLevel));
            existing.SetSourceDurations(normal,hero);
            existing.SetSourceTargetRules(SourceTargetRules);
            existing.Duration=activeDuration;
            existing.RefreshHexDuration(duration);
        }
        else
        {
            var transferred=new RuntimeHexBuff(_moveSpeed,_transformationTypeId,_movementForm);
            transferred.BindBuffObjectData(Rawcode,ObjectData,Level,Caster,SourceAbility);
            transferred.CopyInstalledSourceContext(this);
            transferred.SetLevel(Level,Math.Max(Level,MaxLevel));
            transferred.SetSourceDurations(normal,hero);
            transferred.SetSourceTargetRules(SourceTargetRules);
            if(duration==0)duration=.01f;
            transferred.ApplyDuration(duration,duration);
            recipient.AddAbility(transferred);
        }
        Owner.RemoveAbility(this);
    }
    public void RefreshHexDuration(float duration)
    {
        if(duration<=0)
        {
            ApplyDuration(duration,duration);
            RefreshExpiration();
        }
        // 0434f0 cancels the native timer; 0438c0 then reports zero remaining.
        // A positive recast must restart that timer even after permanent Hex.
        else if(Permanent||duration>RemainingSeconds)
        {
            ApplyDuration(duration,duration);
            RefreshExpiration();
        }
    }
    protected override void OnBuffAdd()
    {
        Owner.AddState(StateModType.Silence);
        Owner.AddState(StateModType.Disarm);
        _appliedSpeed=Owner.MoveSpeed-_moveSpeed;
        Owner.SpeedBonus-=_appliedSpeed;
        Owner.Stats.AddMovementSpeedLimits(this);
        if(!string.IsNullOrWhiteSpace(_transformationTypeId))
        {
            _previousSkinTypeId=Owner.SkinTypeId;
            _appliedSkinTypeId=_transformationTypeId;
            Owner.SkinTypeId=_appliedSkinTypeId;
        }
    }
    protected override void OnBuffRemove()
    {
        Owner.Stats.RemoveMovementSpeedLimits(this);
        Owner.RemoveState(StateModType.Silence);
        Owner.RemoveState(StateModType.Disarm);
        Owner.SpeedBonus+=_appliedSpeed;
        _appliedSpeed=0;
        // Do not undo a newer skin effect that replaced Hex while it was active.
        if(_appliedSkinTypeId.Length>0
            &&Owner.SkinTypeId.Equals(_appliedSkinTypeId,StringComparison.OrdinalIgnoreCase))
            Owner.SkinTypeId=_previousSkinTypeId;
        _appliedSkinTypeId="";
    }
}
