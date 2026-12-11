using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityMetamorphosis（AEme）：切换到 UnitID 形态并在持续时间后恢复。</summary>


public sealed class RuntimeMetamorphosisAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public string NormalFormUnitId { get; private set; }="";
    public string AlternateFormUnitId { get; private set; }="";
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public float LifeBonus { get; private set; }
    public string MorphBuffRawcode { get; private set; }="";
    // EXSetAbilityAEmeDataA writes the runtime removal form (+0xfc).
    // YDWEUnitTransform sets this field and removes the ability without casting.
    // Keep it independent of level data and of the alternate UnitID field.
    string _ydweRemovalForm;
    public override void OnRemove()
    {
        string form=_ydweRemovalForm;
        _ydweRemovalForm=null;
        if(form!=null&&Owner is { Removed:false, Alive:true })
            UnitFactory.Transform(objects,Owner,form);
    }

    public void RefreshMetamorphosisData()
    {
        int level=Math.Max(1,Level);
        NormalFormUnitId=Normalize(RuntimeAbilityNumbers.ReadString(ObjectData,"DataA",level));
        AlternateFormUnitId=Normalize(RuntimeAbilityNumbers.ReadString(ObjectData,"UnitID",level));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,NormalDuration));
        // 原版 FUN_6f6108c0: 生命加成=DataE(WE 名"变换单位生命值奖励", 500);
        // DataD 是"着陆延迟"; 观测到的第二笔 +500 (this+0x1a8) 初始化点未追踪到,
        // 不能断言为法力加成, 故 C# 只实现生命加成。
        LifeBonus=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0));
        MorphBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level));
    }

    public override void OnLevelUp()=>RefreshMetamorphosisData();
    public override void OnLevelDown()=>RefreshMetamorphosisData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target==null&&Owner!=null&&AlternateFormUnitId.Length==4;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        UnitLegacy owner=Owner;
        if(owner==null||!UnitFactory.Transform(objects,owner,AlternateFormUnitId))return;
        foreach(RuntimeMetamorphosisBuff old in owner.Abilities
                    .OfType<RuntimeMetamorphosisBuff>().ToArray())
            owner.RemoveAbility(old);
        var buff=new RuntimeMetamorphosisBuff(objects,NormalFormUnitId,LifeBonus);
        buff.AlternateFormUnitId=AlternateFormUnitId;
        BuffTypeData data=objects?.GetBuff(MorphBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(MorphBuffRawcode,data,
            Math.Max(1,Level),owner,this);
        else buff.BindObjectData(MorphBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=owner.IsHero?HeroDuration:NormalDuration;
        // 6108c0 creates the timed BEme only for a positive duration.
        // Our marker also carries form identity/HP; zero must not schedule
        // its removal on the next tick and undo a permanent campaign form.
        buff.Permanent=buff.Duration<=0;
        owner.AddAbility(buff);
    }

    static string Normalize(string value)=>string.IsNullOrWhiteSpace(value)
        ||value=="-"||value.Length<4?"":value[..4];
}


public sealed class RuntimeMetamorphosisBuff : Buff

{
    readonly War3ObjectData _objects;
    readonly string _normalFormUnitId;
    readonly float _lifeBonus;
    public RuntimeMetamorphosisBuff(
    War3ObjectData objects,string normalFormUnitId,float lifeBonus) { _objects=objects; _normalFormUnitId=normalFormUnitId; _lifeBonus=lifeBonus; _magic=false; }


    public override bool ShowsDurationBar=>true;
    public string NormalFormUnitId=>_normalFormUnitId;
    public string AlternateFormUnitId { get; set; }="";
    public override bool AutoDispel=>false;
    public override string Name=>ObjectData?.GetString("Bufftip","Metamorphosis")
        ??"Metamorphosis";
    protected override void OnBuffAdd()
    {
        if(Owner!=null)
        {
            Owner.MaxLifeBonus+=_lifeBonus;
            Owner.Life=MathF.Min(Owner.MaxLife,Owner.Life+_lifeBonus);
        }
        Owner?.AnimationProperties.Add("alternate");
        if(Owner!=null)Owner.AnimationRequestVersion++;
    }
    protected override void OnBuffRemove()
    {
        if(Owner!=null)
        {
            Owner.MaxLifeBonus-=_lifeBonus;
            Owner.Life=MathF.Min(Owner.Life,Owner.MaxLife);
        }
        if(Owner?.Alive==true&&_normalFormUnitId.Length==4)
            UnitFactory.Transform(_objects,Owner,_normalFormUnitId);
        Owner?.AnimationProperties.Remove("alternate");
        if(Owner!=null)Owner.AnimationRequestVersion++;
    }
}
