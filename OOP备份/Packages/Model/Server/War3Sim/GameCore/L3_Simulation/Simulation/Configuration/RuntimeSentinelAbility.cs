using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilitySentinel（Aesn）：对树木放置持续视野标记。DotA 的 A1VH 依赖
/// destructable 目标进入 SpellEffect 事件，随后由 JASS 改发 Agra 抓树订单。
/// </summary>


public sealed class RuntimeSentinelAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Destructable;
    public float Duration { get; private set; }
    public float SightRadius { get; private set; }
    public float Height { get; private set; }
    public int DetectionType { get; private set; }
    public string EffectRawcode { get; private set; }="";
    public string EffectArt { get; private set; }="";
    public EntityRef<War3SpecialEffect> LastSentinelEffect { get; private set; }

    public void RefreshSentinelData()
    {
        int level=Math.Max(1,Level);
        Duration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        SightRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        Height=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        DetectionType=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataD",level,0);
        EffectRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"EfctID",level);
        if(EffectRawcode.Length>4)EffectRawcode=EffectRawcode[..4];
        EffectArt=ResolveEffectArt(EffectRawcode);
        // XEsn 只保存视野/遮挡效果参数，树上的可见猫头鹰来自能力 Missileart。
        if(string.IsNullOrWhiteSpace(EffectArt))EffectArt=MissileArt;
    }

    public override void OnLevelUp()=>RefreshSentinelData();
    public override void OnLevelDown()=>RefreshSentinelData();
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
        // ★ D-10: 旧实现只播视觉模型, SightRadius(DataB)/DetectionType(DataD)
        //   读进来却从不被消费 —— 猫头鹰看得见但没有视野、也不侦测隐形。
        //   现挂上共用视野锚点: 生成一个不可见单位提供 DataB 视野(由
        //   War3FogOfWar.Update 从 Stats.SightRadius 消费), 并对范围内敌对隐形
        //   单位挂 Detect。Duration<=0 按原版语义视为永久。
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
