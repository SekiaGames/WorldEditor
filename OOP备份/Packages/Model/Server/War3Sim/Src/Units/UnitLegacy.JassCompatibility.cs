namespace ET.OpenWC3;



public sealed partial class UnitLegacy
{
    // Transport ownership is a simulation relation, not an order heuristic.
    // Cargo abilities update this when load/unload completes; JASS queries read it directly.
    public UnitLegacy TransportUnit => Cargo.Entity?.Carrier;
    // Cached from UnitData.race so IsUnitRace does not need object-data access at
    // query time. UsesFood is per instance because SetUnitUseFood targets a unit.
    public int RaceId { get => State.RaceId; set => State.RaceId = value; }
    // Preserve object-data races such as commoner, which all map to RACE_OTHER.
    public string ObjectDataRace { get => State.ObjectDataRace; set => State.ObjectDataRace = value; }
    // UnitData.race=critters is distinct from the generic "other" race even
    // though both map to JASS RACE_OTHER. Keep the object-data distinction for
    // automatic acquisition and kill rewards.
    public bool IsCritter { get => State.IsCritter; set => State.IsCritter = value; }
    public bool UsesFood { get => State.UsesFood; set => State.UsesFood = value; }
    public int UpgradeProgressPercent { get => State.UpgradeProgressPercent; set => State.UpgradeProgressPercent = value; }
    public UnitRallyPoint RallyRecord => EcsUnit?.GetComponent<UnitRallyPoint>();
    internal UnitRallyPoint GetOrAddRallyRecord()
    {
        Unit unit = EcsUnit;
        return unit?.GetComponent<UnitRallyPoint>() ?? unit?.AddComponent<UnitRallyPoint>();
    }
    internal bool RallyTargetVisible(float x,float y)=>World?.FogOfWar?.IsVisibleForTargeting(PlayerId,x,y)!=false;
    // Compatibility query over the record. Saved coordinates remain available via RallyRecord.
    public Vec2? RallyPoint
    {
        get
        {
            UnitRallyPoint rally=RallyRecord;
            if(rally==null)return null;
            object target=rally.Target24;
            bool valid=target is UnitLegacy unit?!unit.FullyRemoved:target is ET.OpenWC3.Game.JassGameNatives.DestructableRef widget&&!widget.RallyRemoved;
            bool hidden=target is UnitLegacy hiddenUnit&&hiddenUnit.Hidden;
            Vec2 position=target is UnitLegacy targetUnit?targetUnit.Pos:target is ET.OpenWC3.Game.JassGameNatives.DestructableRef pointWidget?pointWidget.Position:default;
            // Existing host fog service projects native 652620 point gate; manager/cheat context remains pending.
            bool allowed=World?.FogOfWar?.IsVisibleForTargeting(PlayerId,position.X,position.Y)!=false;
            return RallyPointPolicy.TryGetPoint(rally,this,target,valid,hidden,position,allowed,out var result)?result:null;
        }
        set { UnitRallyPoint record=GetOrAddRallyRecord(); if(record==null)return; if(value is Vec2 point)RallyPointPolicy.SetPoint(record,point);else RallyPointPolicy.Clear(record); }
    }
    public object RallyWidget=>RallyRecord?.Target24;
    public int RallyVersion { get; internal set; }
    internal void NotifyRallyRecordChanged()=>RallyVersion++;
    internal bool CanSeeRallyTarget(UnitLegacy target)
    {
        if(World==null||target==null||!ReferenceEquals(World,target.World)||(uint)PlayerId>=16)return false;
        uint sightMask=1u<<PlayerId,detectionMask=0;
        for(int donor=0;donor<16;donor++)
        {
            if(donor!=PlayerId&&World.PlayerVisionSharingQuery(donor,PlayerId))sightMask|=1u<<donor;
            if(target.IsDetectedByPlayer(donor))detectionMask|=1u<<donor;
        }
        return VisionMaskCheck.Visible(true,target.Invisible,target.PlayerId,sightMask,detectionMask,false,
            ()=>World.FogOfWar?.IsVisibleForTargeting(PlayerId,target.Pos.X,target.Pos.Y)!=false,
            ()=>target.HasSharedVisionWith(PlayerId));
    }
    public bool PermanentSleepAllowed { get => State.PermanentSleepAllowed; set => State.PermanentSleepAllowed = value; }
    internal EntityRef<UnitLookAt> _lookAtBound;
    internal string _lookAtBoneFallback { get => State.LookAtBoneFallback; set => State.LookAtBoneFallback = value; }
    internal UnitLegacy _lookAtTargetFallback { get => State.LookAtTargetFallback; set => State.LookAtTargetFallback = value; }
    internal float _lookAtOffsetXFallback { get => State.LookAtOffsetXFallback; set => State.LookAtOffsetXFallback = value; }
    internal float _lookAtOffsetYFallback { get => State.LookAtOffsetYFallback; set => State.LookAtOffsetYFallback = value; }
    internal float _lookAtOffsetZFallback { get => State.LookAtOffsetZFallback; set => State.LookAtOffsetZFallback = value; }

    public string LookAtBone
    {
        get => _lookAtBound.Entity is { } lookAt ? lookAt.Bone : _lookAtBoneFallback;
        set
        {
            if (_lookAtBound.Entity is { } lookAt) lookAt.Bone = value;
            else _lookAtBoneFallback = value;
        }
    }

    public UnitLegacy LookAtTarget
    {
        get => _lookAtBound.Entity is { } lookAt ? lookAt.Target : _lookAtTargetFallback;
        set
        {
            if (_lookAtBound.Entity is { } lookAt) lookAt.Target = value;
            else _lookAtTargetFallback = value;
        }
    }

    public float LookAtOffsetX
    {
        get => _lookAtBound.Entity is { } lookAt ? lookAt.OffsetX : _lookAtOffsetXFallback;
        set
        {
            if (_lookAtBound.Entity is { } lookAt) lookAt.OffsetX = value;
            else _lookAtOffsetXFallback = value;
        }
    }

    public float LookAtOffsetY
    {
        get => _lookAtBound.Entity is { } lookAt ? lookAt.OffsetY : _lookAtOffsetYFallback;
        set
        {
            if (_lookAtBound.Entity is { } lookAt) lookAt.OffsetY = value;
            else _lookAtOffsetYFallback = value;
        }
    }

    public float LookAtOffsetZ
    {
        get => _lookAtBound.Entity is { } lookAt ? lookAt.OffsetZ : _lookAtOffsetZFallback;
        set
        {
            if (_lookAtBound.Entity is { } lookAt) lookAt.OffsetZ = value;
            else _lookAtOffsetZFallback = value;
        }
    }

}
