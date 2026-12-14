using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilitySentinel（Aesn）：对树木放置持续视野标记。DotA 的 A1VH 依赖
/// destructable 目标进入 SpellEffect 事件，随后由 JASS 改发 Agra 抓树订单。
/// </summary>


public sealed class RuntimeSentinelAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Destructable;
    public float Duration=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float SightRadius=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float Height=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public int DetectionType=>GetLevelInt("DataD",0,0);
    public string EffectRawcode { get { string value=GetLevelString("EfctID",0);
        return value.Length>4?value[..4]:value; } }
    public string EffectArt { get {
        string art=ResolveEffectArt(EffectRawcode);
        return string.IsNullOrWhiteSpace(art)?MissileArt:art; } }
    public EntityRef<War3SpecialEffect> LastSentinelEffect { get; private set; }

    public override bool CheckCanTargetDestructable(object target,Vec2 point)
        =>target is JassGameNatives.DestructableRef
        {
            Removed:false,
            Life:>0,
        };

    public override void OnEffectDestructable(object target,Vec2 point)
    {
        if(target is not JassGameNatives.DestructableRef tree
            ||tree.Removed||tree.Life<=0||Owner?.World==null)return;
        Vec2 position=tree.Position;
        if(!string.IsNullOrWhiteSpace(EffectArt))
            LastSentinelEffect=Owner.World.AddSpecialEffect(
                EffectArt,position,lifeSpan:Duration,height:Height);
        Unit ownerUnit=Owner?.EcsUnit;
        if(ownerUnit!=null)
        {
            UnitSentinelSight sight=ownerUnit.AddComponent<UnitSentinelSight>();
            sight.Objects=objects;
            sight.OwnerId=Owner.SimulationId;
            sight.Position=position;
            sight.Remaining=Duration;
            sight.SightRadius=SightRadius;
            sight.DetectionType=DetectionType;
        }
    }

    string ResolveEffectArt(string rawcode)
    {
        BuffTypeData effect=objects?.GetBuff(rawcode);
        if(effect==null)return "";
        foreach(string field in new[]{"EffectArt","Effectart","BuffArt","Buffart"})
        {
            string value=effect.GetString(field,"");
            if(!string.IsNullOrWhiteSpace(value)&&value!="_")
                return value.SplitConfig(',',StringSplitOptions.TrimEntries
                    |StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??"";
        }
        return "";
    }
}
