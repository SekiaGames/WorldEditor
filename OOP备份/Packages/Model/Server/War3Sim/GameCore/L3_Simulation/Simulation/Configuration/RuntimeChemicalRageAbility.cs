using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// Chemical Rage（ANcr）：变为 UnitID 指定的替代单位，持续时间结束后恢复
/// DataA 指定的普通单位。DataB-F 是原生变身管线参数，当前保留可观测值，
/// 不重复叠加替代单位物编已经携带的战斗属性。
/// </summary>


public sealed class RuntimeChemicalRageAbility : Ability
{
    readonly War3ObjectData objects;
    public RuntimeChemicalRageAbility(War3ObjectData objects) { this.objects = objects;  }
    UnitChemicalRage State()=>Owner?.EcsUnit?.GetComponent<UnitChemicalRage>();
    UnitChemicalRage Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitChemicalRage>()??u.AddComponent<UnitChemicalRage>();}return s;}
    public void HoldRageLock()
    {var s=Ensure();if(s!=null&&s.Locks++==0)Disable(AbilityDisableType.Transformation);}
    public void ReleaseRageLock()
    {var s=State();if(s!=null&&s.Locks>0&&--s.Locks==0)Enable(AbilityDisableType.Transformation);}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public string NormalFormUnitId { get; private set; }="";
    public string AlternateFormUnitId { get; private set; }="";
    public int MorphingFlags { get; private set; }
    public float DataC { get; private set; }
    public float DataD { get; private set; }
    public float DataE { get; private set; }
    public float DataF { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string MorphBuffRawcode { get; private set; }="";

    public void RefreshChemicalRageData()
    {
        int level=Math.Max(1,Level);
        NormalFormUnitId=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"DataA",level));
        AlternateFormUnitId=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level));
        MorphingFlags=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataB",level,0);
        DataC=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0);
        DataD=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0);
        DataE=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0);
        DataF=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataF",level,0);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        MorphBuffRawcode=Normalize(RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level));
    }

    public override void OnLevelUp()=>RefreshChemicalRageData();
    public override void OnLevelDown()=>RefreshChemicalRageData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        Owner!=null&&!string.IsNullOrEmpty(AlternateFormUnitId);

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner==null||!UnitFactory.Transform(objects,Owner,AlternateFormUnitId))
            return;
        foreach(RuntimeChemicalRageBuff existing in Owner.Abilities
                    .OfType<RuntimeChemicalRageBuff>().ToArray())
            Owner.RemoveAbility(existing);
        var buff=new RuntimeChemicalRageBuff(objects,NormalFormUnitId)
            {Caster=Owner,SourceAbility=this};
        BuffTypeData data=objects?.GetBuff(MorphBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(MorphBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else buff.BindObjectData(MorphBuffRawcode,ObjectData,Math.Max(1,Level));
        buff.Duration=Owner.IsHero?HeroDuration:NormalDuration;
        Owner.AddAbility(buff);
    }

    static string Normalize(string rawcode)
    {
        if(string.IsNullOrWhiteSpace(rawcode)||rawcode=="-")return "";
        return rawcode.Length>4?rawcode[..4]:rawcode;
    }
}


public sealed class RuntimeChemicalRageBuff : Buff

{
    readonly War3ObjectData _objects;
    readonly string _normalFormUnitId;
    public RuntimeChemicalRageBuff(
    War3ObjectData objects,string normalFormUnitId) { _objects=objects; _normalFormUnitId=normalFormUnitId; _magic=false; }

    public override bool ShowsDurationBar=>true;
    public override bool AutoDispel=>false;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Chemical Rage")??"Chemical Rage";
    public string NormalFormUnitId=>_normalFormUnitId;
    protected override void OnBuffAdd()
    {
        if (Owner?.World != null)
            ET.EventSystem.Instance.Publish(Owner.World.SceneRef.Entity,
                new War3ChemicalRageStarted { Owner = Owner, Source = SourceAbility });
    }
    protected override void OnBuffRemove()
    {
        if (Owner?.World != null)
            ET.EventSystem.Instance.Publish(Owner.World.SceneRef.Entity,
                new War3ChemicalRageEnded
                {
                    Owner = Owner, Source = SourceAbility, Objects = _objects,
                    NormalFormUnitId = _normalFormUnitId,
                });
    }
}
