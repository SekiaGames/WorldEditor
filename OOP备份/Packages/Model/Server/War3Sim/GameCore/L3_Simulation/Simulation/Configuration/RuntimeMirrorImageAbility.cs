using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityMirrorImage（AOmi）：DataA 创建数量，DataB/DataC 分别为幻象
/// 出伤/承伤倍率，DataD 为创建延迟。
/// </summary>


public sealed class RuntimeMirrorImageAbility(War3ObjectData objects) : Ability
{
    int _pendingImages;
    float _delayRemaining;
    bool _creationPending;
    bool _phased;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public int ImageCount { get; private set; }
    public float DamageDealtFactor { get; private set; }
    public float DamageReceivedFactor { get; private set; }
    public float AnimationDelay { get; private set; }
    public float PlacementRadius { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string IllusionBuffRawcode { get; private set; }="";
    public override bool TickRunsWhilePaused=>_creationPending;
    UnitMirrorImages State()=>Owner?.EcsUnit?.GetComponent<UnitMirrorImages>();
    UnitMirrorImages Ensure(){var s=State();if(s==null){var u=Owner?.EcsUnit;if(u!=null)s=u.GetComponent<UnitMirrorImages>()??u.AddComponent<UnitMirrorImages>();}return s;}
    List<UnitLegacy> CreatedImages=>Ensure()?.LastCreated;

    public void RefreshMirrorImageData()
    {
        int level=Math.Max(1,Level);
        ImageCount=Math.Clamp(RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0),0,9);
        DamageDealtFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        DamageReceivedFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,1));
        AnimationDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataD",level,0));
        PlacementRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Rng",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        IllusionBuffRawcode=RuntimeIllusionModifierBuff.ReadBuffRawcode(ObjectData,level);
    }

    public override void OnLevelUp()=>RefreshMirrorImageData();
    public override void OnLevelDown()=>RefreshMirrorImageData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        // 613670 -> vtable+3e4 (629fb0) kills the previous generation first.
        foreach(UnitLegacy old in CreatedImages)
            if(old.Alive&&!old.Removed)old.Death.Die(null);
        // 613670 -> 46f330(LAB_629ef0): remove both polarities of
        // dispellable magic effects, preserving the native BIsv exception.
        foreach(Buff buff in Owner.Abilities.OfType<Buff>().Where(buff=>buff.Magic
                    &&buff.AutoDispel&&!buff.Rawcode.Equals("BIsv",StringComparison.Ordinal)).ToArray())
            Owner.RemoveAbility(buff);
        CreatedImages.Clear();
        _pendingImages=ImageCount;
        _creationPending=true;
        _delayRemaining=AnimationDelay;
        if(!_phased){Owner.AddState(StateModType.Phased);_phased=true;}
        if(_delayRemaining<=0)CreatePendingImages();
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!_creationPending)return;
        _delayRemaining-=dt;
        if(_delayRemaining<=0)CreatePendingImages();
    }

    void RestoreCaster()
    {
        if(!_phased)return;
        Owner?.RemoveState(StateModType.Phased);_phased=false;
    }
    public override void OnRemove(){_creationPending=false;_pendingImages=0;RestoreCaster();}
    public override void OnDeath(){base.OnDeath();_creationPending=false;_pendingImages=0;RestoreCaster();}

    internal static Vec2 FormationOffset(int index,int slots,float radius,float facing)
    {
        // 61e800 -> 8826f0 -> 4df530: (sin(a), cos(a)), then owner yaw.
        float angle=MathF.PI*2*index/slots;
        float x=MathF.Sin(angle)*radius,y=MathF.Cos(angle)*radius;
        return new Vec2(x*MathF.Cos(facing)-y*MathF.Sin(facing),
            x*MathF.Sin(facing)+y*MathF.Cos(facing));
    }

    void CreatePendingImages()
    {
        _creationPending=false;
        UnitLegacy owner=Owner;
        World world=owner?.World;
        if(world==null||!owner.Alive||string.IsNullOrWhiteSpace(owner.TypeId))
        {
            _pendingImages=0;
            RestoreCaster();
            return;
        }
        int count=_pendingImages;
        _pendingImages=0;
        int heroLevel=owner.GetAbility<Hero>()?.HeroLevel??0;
        // 62e030 uses 3f78b0 (Dur) for every image, without a hero-rule query.
        float duration=NormalDuration;
        Vec2 origin=owner.Pos;
        int slots=count+1,realSlot=world.Rng.Next(slots);
        float facing=owner.Facing;
        RestoreCaster();
        world.SetUnitPosition(owner,origin+FormationOffset(realSlot,slots,PlacementRadius,facing));
        for(int index=0;index<slots;index++)
        {
            if(index==realSlot)continue;
            Vec2 position=origin+FormationOffset(index,slots,PlacementRadius,facing);
            UnitLegacy image=UnitFactory.Create(objects,owner.TypeId,owner.Team,
                position,owner.Facing,heroLevel:heroLevel,bind:world.BindCreatedUnit);
            image.PlayerId=owner.PlayerId;
            image.TeamColorIndex=owner.TeamColorIndex;
            image.IsIllusion=true;
            UnitFactory.CopyIllusionHeroAttributes(owner,image);
            // 61fbe0 preserves the copied unit's original summoned bit.
            image.Classifications=(image.Classifications&~Classification.Summoned)
                |(owner.Classifications&Classification.Summoned);
            // Identification is observer-relative, applied by presentation.
            image.VertexColorRgba=owner.VertexColorRgba;
            image.VisualScale=owner.VisualScale;
            image.VisualScaleX=owner.VisualScaleX;
            image.VisualScaleY=owner.VisualScaleY;
            image.VisualScaleZ=owner.VisualScaleZ;
            world.SpawnViaCreateUnit(image);
            UnitFactory.CompleteIllusionCopy(owner,image);
            if(duration>0)
                RuntimeAbilityFactory.ApplyTimedLife(objects,image,"BTLF",duration);
            var modifier=new RuntimeIllusionModifierBuff(
                DamageDealtFactor,DamageReceivedFactor,"Mirror Image");
            BuffTypeData buffData=objects?.GetBuff(IllusionBuffRawcode);
            if(buffData!=null)modifier.BindBuffObjectData(IllusionBuffRawcode,
                buffData,Math.Max(1,Level),owner,this);
            else modifier.BindObjectData(IllusionBuffRawcode,ObjectData,
                Math.Max(1,Level));
            modifier.Duration=duration>0?duration:1_000_000;
            image.AddAbility(modifier);
            CreatedImages.Add(image);
            EventBus.Fire(world, new EventContext
            {
                Event=GameEvent.UnitSummoned,
                Source=owner,
                Target=image,
                TriggerUnit=owner,
                TriggerPlayerId=owner.PlayerId,
                SummoningUnit=owner,
                SummonedUnit=image,
            });
        }
    }
}

