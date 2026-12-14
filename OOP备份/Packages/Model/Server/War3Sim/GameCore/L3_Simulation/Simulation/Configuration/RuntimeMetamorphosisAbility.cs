using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityMetamorphosis（AEme）：切换到 UnitID 形态并在持续时间后恢复。</summary>

public sealed class RuntimeMetamorphosisAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public string NormalFormUnitId=>Normalize(GetLevelString("DataA",0));
    public string AlternateFormUnitId=>Normalize(GetLevelString("UnitID",0));
    public float LifeBonus=>Math.Max(0,GetLevelFloat("DataE",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string MorphBuffRawcode=>Normalize(GetLevelString("BuffID",0));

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
    internal War3ObjectData Objects=>_objects;
    internal float LifeBonus=>_lifeBonus;
    protected override void OnBuffAdd()=>MetamorphosisBuffSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>MetamorphosisBuffSystem.OnBuffRemove(this);
    public string AlternateFormUnitId { get; set; }="";
    public override bool AutoDispel=>false;
    public override string Name=>ObjectData?.GetString("Bufftip","Metamorphosis")
        ??"Metamorphosis";

}
