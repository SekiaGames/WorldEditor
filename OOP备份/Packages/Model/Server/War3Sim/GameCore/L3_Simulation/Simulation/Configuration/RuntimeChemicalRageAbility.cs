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
    internal War3ObjectData Objects=>objects;
    readonly War3ObjectData objects;
    public RuntimeChemicalRageAbility(War3ObjectData objects) { this.objects = objects;  }
    UnitChemicalRage State()=>Owner?.EcsUnit?.GetComponent<UnitChemicalRage>();
    UnitChemicalRage Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitChemicalRage>()??u.AddComponent<UnitChemicalRage>();}return s;}
    public void HoldRageLock()
    {var s=Ensure();if(s!=null&&s.Locks++==0)Disable(AbilityDisableType.Transformation);}
    public void ReleaseRageLock()
    {var s=State();if(s!=null&&s.Locks>0&&--s.Locks==0)Enable(AbilityDisableType.Transformation);}
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public string NormalFormUnitId=>Normalize(GetLevelString("DataA",0));
    public string AlternateFormUnitId=>Normalize(GetLevelString("UnitID",0));
    public int MorphingFlags=>GetLevelInt("DataB",0,0);
    public float DataC=>GetLevelFloat("DataC",0,0);
    public float DataD=>GetLevelFloat("DataD",0,0);
    public float DataE=>GetLevelFloat("DataE",0,0);
    public float DataF=>GetLevelFloat("DataF",0,0);
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string MorphBuffRawcode=>Normalize(GetLevelString("BuffID",0));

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
    internal War3ObjectData Objects=>_objects;
    protected override void OnBuffAdd()=>ChemicalRageBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>ChemicalRageBuffSystem.OnBuffRemove(this);

}
