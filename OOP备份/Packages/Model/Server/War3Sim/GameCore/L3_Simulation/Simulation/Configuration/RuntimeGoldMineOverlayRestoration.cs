using System;
using ET.OpenWC3.War3Formats;

namespace ET.OpenWC3.Game;

/// <summary>
/// Haunted/Entangled Gold Mine is an overlay for the neutral mine. When the
/// overlay is destroyed or cancelled Game.dll exposes the neutral mine again,
/// preserving the remaining gold instead of deleting the resource node.
///
/// The native death handler 4ab0b0 resolves the linked Agld mine and copies
/// the current resource amount back to it. Preserve its type and identity.
/// </summary>


public sealed class RuntimeGoldMineOverlayRestoration : Ability
{
    internal void ApplyOnRemove()
    {
        RestoreNeutralMine();
    }

    internal void ApplyOnAdd()
    {
        _overlay=Owner;
                if(Owner?.World!=null)Link();
    }

    internal void ApplyOnSpawn()
    {
        _world=Owner?.World??_world;Link();
    }

    readonly War3ObjectData _objects;
    readonly int _neutralPlayerId;
    readonly int _neutralTeam;
    readonly PathingTextureMask _neutralPathing;
    readonly Vec2 _position;
    readonly float _facing;
    readonly int _snapshotResources;
    readonly string _neutralType;
    UnitLegacy _source;
    internal World _world;
    UnitLegacy _overlay;
    bool Linked
    {
        get => GoldMineOverlaySystem.Linked(this);
        set => GoldMineOverlaySystem.SetLinked(this, value);
    }
    bool Restored
    {
        get => GoldMineOverlaySystem.Restored(this);
        set => GoldMineOverlaySystem.SetRestored(this, value);
    }

    public RuntimeGoldMineOverlayRestoration(
        War3ObjectData objects,int neutralPlayerId,int neutralTeam,
        PathingTextureMask neutralPathing,Vec2 position,float facing,int resources,
        string neutralType=GoldMineIdentity.NeutralType)
    {
        _objects=objects;
        _neutralPlayerId=neutralPlayerId;
        _neutralTeam=neutralTeam;
        _neutralPathing=neutralPathing;
        _position=position;
        _facing=facing;
        _snapshotResources=resources;
        _neutralType=neutralType;
    }

    public RuntimeGoldMineOverlayRestoration(War3ObjectData objects,UnitLegacy source)
        :this(objects,source.PlayerId,source.Team,source.PathingTexture,
            source.Pos,source.Facing,source.ResourceAmount,source.TypeId)
    { _world=source.World;_source=source; }

    public override string Name=>"Gold Mine Overlay";
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    public void ReactTargetTerminated(UnitLegacy source)=>OnTargetTerminated(source);
    void OnTargetTerminated(UnitLegacy source)
    {

        RestoreNeutralMine();
    }

    internal void Link()
    {
        if(Linked||_source==null||Owner?.World==null)return;
        _world=Owner.World;
        if(_source.World==null){_source.Hidden=true;_world.Spawn(_source);}
        Linked=Owner.GetAbility<CAbilityPossessedGoldMine>()?.BindUnderlying(_source)==true;
    }
    public override void OnDeath()=>RestoreNeutralMine();


    void RestoreNeutralMine()
    {
        if(Restored||_objects==null)return;
        UnitLegacy overlay=Owner??_overlay;
        World? world=overlay?.World??_world;
        if(world==null)return;
        // Exhaustion consumes the underlying resource node as well. Only an
        // overlay destroyed/cancelled with gold remaining exposes a neutral mine.
        int resources=Math.Max(0,overlay?.ResourceAmount??_snapshotResources);
        if(_source!=null)
        {
            if(GoldMineIdentity.ResourceAbility(_source) is not CAbilityGoldMine ordinary){Restored=true;return;}
            ordinary.OverlayCc=null; // 4ab0b0 clears forward identity before the resource-zero branch.
        }
        if(resources==0)
        {
            Restored=true;
            // 4ab0b0 ->67b310 writes zero life; the death observer schedules its own 019f.
            if(_source!=null&&!_source.Retired)_source.Death.QueueZeroLife019F();
            return;
        }
        if(_objects.Get(_neutralType)==null)return;
        if(_source!=null)
        {
            Restored=true;
            if(_source.Retired)return;
            _source.ResourceAmount=resources;
            _source.Hidden=false;
            if(GoldMineIdentity.ResourceAbility(overlay) is CAbilityPossessedGoldMine possessed)possessed.Underlying84=null;
            return;
        }
        UnitLegacy neutral=ET.OpenWC3.Game.UnitFactory.Create(_objects,_neutralType,_neutralTeam,_position,_facing,bind:_world.BindCreatedUnit);
        if(neutral==null)return;
        Restored=true;
        neutral.PlayerId=_neutralPlayerId;
        // 优先保留死亡时剩余黄金，快照只用于缺失拥有者时的回退。
        neutral.ResourceAmount=resources;
        if(_neutralPathing!=null)neutral.PathingTexture=_neutralPathing;
        world.Spawn(neutral);
    }
}
