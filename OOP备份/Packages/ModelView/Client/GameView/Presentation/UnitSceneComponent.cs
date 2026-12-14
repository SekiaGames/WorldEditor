using Random = System.Random;
using ET.WorldEditor.Game.Legacy;
using Godot;
using ET.Client;
using System;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

[EnableClass]
public sealed class UnitSceneComponent
{
    public int OwnerId;
    private Unit _owner;
    private EntityRef<UnitVisualComponent> _visualRef;

    public Unit Owner
    {
        get
        {
            if (_owner != null && _owner.SimulationId == OwnerId) return _owner;
            _owner = null;
            ET.Client.War3SceneStateView view = _visualRef.Entity != null ? _visualRef.Entity.Scene()?.GetComponent<ET.Client.War3SceneStateView>() : null;
            if (view != null && OwnerId != 0)
            {
                foreach (Unit unit in view.Sim.AllUnits)
                {
                    if (unit == null || unit.SimulationId != OwnerId) continue;
                    _owner = unit;
                    break;
                }
            }
            return _owner;
        }
        set
        {
            _owner = value;
            OwnerId = value != null ? value.SimulationId : 0;
        }
    }

    private UnitVisualComponent Visual => _visualRef.Entity;

    public Node3D Root => Visual?.Root;
    public AnimationPlayer Player => Visual?.Player;
    public bool FogSeen
    {
        get => Visual?.FogSeen ?? false;
        set { if (Visual != null) Visual.FogSeen = value; }
    }
    public bool FogFrozen
    {
        get => Visual?.FogFrozen ?? false;
        private set { if (Visual != null) Visual.FogFrozen = value; }
    }
    private FogSettings Fog => Visual?.Fog ?? FogSettings.None;
    public bool FogMemorial
    {
        get => Visual?.FogMemorial ?? false;
        set { if (Visual != null) Visual.FogMemorial = value; }
    }
    public float Height => Visual?.Height ?? 100f;
    public bool Selected
    {
        get => Visual?.Selected ?? false;
        private set { if (Visual != null) Visual.Selected = value; }
    }

    public EntityRef<ModelEventEmitter> ModelEvents { get; private set; }
    private bool _modelEventsResolved;

    public IReadOnlyList<Node3D> LightNodes => Visual?.LightNodes ?? Array.Empty<Node3D>();

    public ModelEventEmitter ResolveModelEvents(Scene owner)
    {
        if (!_modelEventsResolved)
        {
            _modelEventsResolved = true;
            ModelEvents = ModelEventEmitterSystem.Create(owner, Root);
        }
        return ModelEvents.Entity;
    }

    public EntityRef<ET.Client.MdxRibbonView> Ribbons { get; private set; }
    private bool _ribbonsResolved;

    public ET.Client.MdxRibbonView ResolveRibbons(Scene owner)
    {
        if (!_ribbonsResolved)
        {
            _ribbonsResolved = true;
            Ribbons = MdxRibbonViewSystem.Create(owner, Root, Owner?.TeamColorIndex ?? 0, Fog);
            if (HasTint) ApplyModelTint(AppliedTint);
        }
        return Ribbons.Entity;
    }

    public void TickRibbons(float delta)
    {
        if (FogFrozen) return;
        Ribbons.Entity?.Tick(delta, Root.Visible);
    }

    public static UnitSceneComponent Create(Scene host, PackedScene scene, int teamColorIndex, float scale, bool isBuilding, string scenePath, SceneLight light, FogSettings fog)
    {
        var view = new UnitSceneComponent();
        var root = scene.Instantiate<Node3D>();
        root.Scale = Vector3.One * scale;
        ModelLibrary.ApplyMissingMaterials(root, scenePath);
        EnsureFallbackMaterials(root);

        var tree = root.FindChild("AnimationTree", true, false) as AnimationTree;
        if (tree != null) tree.Active = false;
        AnimationPlayer player = root.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
        UnitVisualComponent visual = host.AddChild<UnitVisualComponent, AnimationPlayer, UnitSceneComponent>(player, view);
        view._visualRef = visual;
        visual.Root = root;
        visual.Player = player;
        visual.Fog = fog;
        if (player != null) player.AnimationFinished += view.OnAnimationFinished;

        view.ApplyTeamColor(teamColorIndex);
        ModelTextureFilter.Apply(root);
        ModelLightRig.Apply(root, light);
        fog.ApplyTo(root);
        visual.LightNodes = CollectLightNodes(root);

        visual.Height = MeasureModelHeight(root, isBuilding, scale);
        return view;
    }

    public static List<Node3D> CollectLightNodes(Node3D root)
    {
        var nodes = new List<Node3D>();
        foreach (Node child in root.FindChildren("*", "Node3D", true, false))
        {
            if (child.HasMeta("war3_light_type")) nodes.Add((Node3D)child);
        }
        return nodes;
    }

    public static void EnsureFallbackMaterials(Node3D root)
    {
        foreach (Node node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D mesh || mesh.Mesh == null || mesh.MaterialOverride != null) continue;
            for (int surface = 0; surface < Math.Min(mesh.Mesh.GetSurfaceCount(), mesh.GetSurfaceOverrideMaterialCount()); surface++)
            {
                if (mesh.GetSurfaceOverrideMaterial(surface) != null) continue;
                if (mesh.Mesh.SurfaceGetMaterial(surface) != null) continue;
                mesh.SetSurfaceOverrideMaterial(surface, new StandardMaterial3D { AlbedoColor = Colors.White });
            }
        }
    }

    public static Color ColorOf(int player) => War3UiSkin.UnitTeamColor(player);

    public void SetTeamColor(int teamColorIndex) => ApplyTeamColor(teamColorIndex);

    public void SyncAppearance(Unit unit, int observerPlayerId, Func<int, int, bool> allied)
    {
        System.Numerics.Vector4 stateColor = UnitStateColor.Get(unit);
        System.Numerics.Vector4 tinted = IllusionPresentation.GetColor(unit, observerPlayerId, stateColor);
        Color tint = new(tinted.X, tinted.Y, tinted.Z, tinted.W);
        if (Mathf.IsEqualApprox(tint.R, AppliedTint.R) && Mathf.IsEqualApprox(tint.G, AppliedTint.G)
            && Mathf.IsEqualApprox(tint.B, AppliedTint.B) && Mathf.IsEqualApprox(tint.A, AppliedTint.A))
        {
            return;
        }
        AppliedTint = tint;
        ApplyModelTint(tint);
    }

    private Color AppliedTint
    {
        get => Visual?.AppliedTint ?? Colors.White;
        set { if (Visual != null) Visual.AppliedTint = value; }
    }

    private Dictionary<Material, Color> BaseGeosetTint => Visual?.BaseGeosetTint;
    private List<Node> FrozenEmitters => Visual?.FrozenEmitters;

    public void SetFogFrozen(bool frozen)
    {
        FogFrozen = frozen;
        if (frozen)
        {
            if (Player != null) Player.Pause();
            StopParticles();
            Ribbons.Entity?.Clear();
            Root.Visible = true;
            return;
        }

        ResumeParticles();
        if (Player != null && !string.IsNullOrEmpty(CurrentAnimation))
            Player.Play(CurrentAnimation);
        Root.Visible = true;
    }

    private void StopParticles()
    {
        FrozenEmitters.Clear();
        foreach (Node node in Root.FindChildren("*", "", true, false))
        {
            if (node is CpuParticles3D cpu)
            {
                cpu.Emitting = false;
                cpu.Visible = false;
                FrozenEmitters.Add(cpu);
            }
            else if (node is GpuParticles3D gpu)
            {
                gpu.Emitting = false;
                gpu.Visible = false;
                FrozenEmitters.Add(gpu);
            }
        }
    }

    private void ResumeParticles()
    {
        foreach (Node node in FrozenEmitters)
        {
            if (!GodotObject.IsInstanceValid(node)) continue;
            switch (node)
            {
                case CpuParticles3D cpu:
                    cpu.Visible = true;
                    cpu.Emitting = true;
                    break;
                case GpuParticles3D gpu:
                    gpu.Visible = true;
                    gpu.Emitting = true;
                    break;
            }
        }
        FrozenEmitters.Clear();
    }

    private void ApplyModelTint(Color tint)
    {
        foreach (Node node in Root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D mesh || mesh.Mesh == null) continue;
            float transparency = 1f - tint.A;
            if (!Mathf.IsEqualApprox(mesh.Transparency, transparency)) mesh.Transparency = transparency;

            for (int surface = 0; surface < Math.Min(mesh.Mesh.GetSurfaceCount(), mesh.GetSurfaceOverrideMaterialCount()); surface++)
            {
                Material material = mesh.MaterialOverride
                    ?? mesh.GetSurfaceOverrideMaterial(surface)
                    ?? mesh.Mesh.SurfaceGetMaterial(surface);
                if (material is not ShaderMaterial shader) continue;

                if (!BaseGeosetTint.TryGetValue(material, out Color baseTint))
                {
                    Variant current = shader.GetShaderParameter("geoset_tint");
                    baseTint = current.VariantType == Variant.Type.Nil
                        ? Colors.White
                        : current.AsColor();
                    BaseGeosetTint[material] = baseTint;
                }
                shader.SetShaderParameter("geoset_tint",
                    new Color(baseTint.R * tint.R, baseTint.G * tint.G, baseTint.B * tint.B, 1f));
                if (shader.Shader?.ResourcePath?.Contains("war3_ribbon", StringComparison.OrdinalIgnoreCase) == true)
                {
                    shader.SetShaderParameter("ribbon_tint", tint);
                }
            }
        }

        foreach (Node node in Root.FindChildren("*", "GPUParticles3D", true, false))
        {
            if (node is not GpuParticles3D particles
                || particles.MaterialOverride is not ShaderMaterial material) continue;
            material.SetShaderParameter("particle_tint", tint);
        }
    }

    private float RenderFacing
    {
        get => Visual?.RenderFacing ?? 0f;
        set { if (Visual != null) Visual.RenderFacing = value; }
    }
    private bool FacingReady
    {
        get => Visual?.FacingReady ?? false;
        set { if (Visual != null) Visual.FacingReady = value; }
    }

    private float SyncFacing(Unit unit, float delta)
    {
        float target = unit.Facing;
        if (!FacingReady || delta >= 1f || delta <= 0f)
        {
            RenderFacing = target;
            FacingReady = true;
            return RenderFacing;
        }

        float diff = Mathf.Wrap(target - RenderFacing, -Mathf.Pi, Mathf.Pi);
        float alpha = 1f - Mathf.Exp(-delta / FacingTime);
        RenderFacing = Mathf.Abs(diff) < 0.001f
            ? target
            : Mathf.Wrap(RenderFacing + diff * alpha, -Mathf.Pi, Mathf.Pi);
        return RenderFacing;
    }

    private const float FacingTime = 0.04f;

    private float FlyTarget
    {
        get => Visual?.FlyTarget ?? 0f;
        set { if (Visual != null) Visual.FlyTarget = value; }
    }
    public float RenderFlyHeight
    {
        get => Visual?.RenderFlyHeight ?? 0f;
        private set { if (Visual != null) Visual.RenderFlyHeight = value; }
    }
    public float FlyHeightSpeed
    {
        get => Visual?.FlyHeightSpeed ?? 0f;
        private set { if (Visual != null) Visual.FlyHeightSpeed = value; }
    }

    public void SyncPlacement(Unit unit, float delta, Func<float, float, float> heightAt)
    {
        float target = unit.FlyHeight;
        if (!Mathf.IsEqualApprox(target, FlyTarget))
        {
            FlyHeightSpeed = Mathf.Abs(target - FlyTarget) / ET.OpenWC3.World.TickSeconds;
            FlyTarget = target;
        }

        float step = Mathf.Max(0f, FlyHeightSpeed) * delta;
        float remaining = target - RenderFlyHeight;
        RenderFlyHeight = delta >= 1f || step <= 0f || Mathf.Abs(remaining) <= step
            ? target
            : RenderFlyHeight + Mathf.Sign(remaining) * step;

        float yaw = SyncFacing(unit, delta);
        float ground = unit.Position.Y;
        float y = ground + RenderFlyHeight;
        if (unit.IsBuilding) y += 12f;
        if (unit.Type != null && unit.Type.Flying) y = Mathf.Max(y, ground + unit.Type.MoveFloor);
        Root.Position = new Vector3(unit.Position.X, y, unit.Position.Z);

        float pitch = 0f;
        float roll = 0f;
        War3UnitType type = unit.Type;
        if (type != null && (type.MaxPitchDegrees != 0f || type.MaxRollDegrees != 0f))
        {
            (pitch, roll) = UnitTerrainTilt.Compute(unit.Position.X, unit.Position.Z, yaw,
                type.TerrainTiltRadius, type.MaxPitchDegrees, type.MaxRollDegrees, heightAt);
        }
        Root.Rotation = new Vector3(pitch, yaw, -roll);
    }

    private void ApplyTeamColor(int teamColorIndex)
    {
        ApplyTeamColorTo(Root, ColorOf(teamColorIndex), teamColorIndex);
        if (!HasTint) return;
        BaseGeosetTint.Clear();
        ApplyModelTint(AppliedTint);
    }

    private bool HasTint => !(AppliedTint.R == 1f && AppliedTint.G == 1f
        && AppliedTint.B == 1f && AppliedTint.A == 1f);

    public static void ApplyTeamColorTo(Node3D root, Color color, int teamColorIndex = -1)
        => TeamColorStyle.Paint(root, color, teamColorIndex, TeamColorTextures.Get, TeamGlowTextures.Get);

    private static float MeasureModelHeight(Node3D root, bool isBuilding, float scale)
    {
        if (root.HasMeta("war3_model_bounds_max"))
        {
            Vector3 max = root.GetMeta("war3_model_bounds_max").AsVector3();
            return UnitStatusBarGeometry.ModelHeight(
                new System.Numerics.Vector3(max.X, max.Y, max.Z), scale);
        }
        return MeasureHeight(root, isBuilding);
    }

    private static float MeasureHeight(Node3D root, bool isBuilding)
    {
        float top = 0f;
        foreach (Node node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D mesh || mesh.Mesh == null) continue;
            if (!VisibleInTree(mesh, root)) continue;

            Aabb box = mesh.Mesh.GetAabb();
            Transform3D local = RelativeTransform(root, mesh);
            for (int corner = 0; corner < 8; corner++)
            {
                var point = new Vector3(
                    (corner & 1) == 0 ? box.Position.X : box.End.X,
                    (corner & 2) == 0 ? box.Position.Y : box.End.Y,
                    (corner & 4) == 0 ? box.Position.Z : box.End.Z);
                float candidate = (local * point).Y;
                if (candidate > top) top = candidate;
            }
        }

        if (top <= 1f) top = isBuilding ? 300f : 120f;
        return top * root.Scale.Y;
    }

    private static Transform3D RelativeTransform(Node3D root, Node3D child)
    {
        Transform3D transform = child.Transform;
        Node parent = child.GetParent();
        while (parent != null && !ReferenceEquals(parent, root))
        {
            if (parent is Node3D parent3D) transform = parent3D.Transform * transform;
            parent = parent.GetParent();
        }
        return transform;
    }

    private static bool VisibleInTree(Node3D node, Node3D root)
    {
        Node current = node;
        while (current != null)
        {
            if (current is Node3D node3D && !node3D.Visible) return false;
            if (ReferenceEquals(current, root)) return true;
            current = current.GetParent();
        }
        return true;
    }

    public void Destroy()
    {
        if (Player != null) Player.AnimationFinished -= OnAnimationFinished;
        _visualRef.Dispose();
    }

    public UnitAnimationState Animation => _visualRef.Entity?.Animation;

    public string CurrentAnimation => Animation.CurrentSequence();

    public bool MorphTransitionActive => Animation.MorphTransitionActive();

    public float MovingHoldSeconds;

    public string PrimaryTag => Animation.CurrentTag();

    public void Play(string kind, float rate = 1f, bool restart = false, string followup = null)
        => Animation.Play(kind, rate, restart, followup);

    public void Refresh(string kind) => Animation.Refresh(kind);

    public void PlayAttack(float rate) => Animation.PlayAttack(rate);

    public void BeginFrame(string harvest) => Animation.BeginFrame(harvest);

    private void OnAnimationFinished(StringName finished) => Animation.NotifyFinished(finished);

    public (string Sequence, float Seconds) PlayMorphTransition(bool reverseForm)
        => Animation.PlayMorphTransition(reverseForm);

    public IReadOnlyList<string> AnimationNames => Animation.AnimationNames();

    public float SequenceLength(string name) => Animation.SequenceLength(name);

    public string SelectPortraitSequence(string primary, IReadOnlyCollection<string> tags,
        string avoid, Random random) => Animation.SelectPortraitSequence(primary, tags, avoid, random);

    public void PlayPortraitSequence(string name, float seconds)
        => Animation.PlayPortraitSequence(name, seconds);

    public void SetBuildProgress(float progress)
    {
        Seek(ConstructionBirth(), progress);
    }

    public void SetUpgradeProgress(float progress, IReadOnlyCollection<string> properties)
    {
        Seek(UpgradeBirth(properties), progress);
    }

    private void Seek(string found, float fraction) => Animation.Seek(found, fraction);

    private string ConstructionBirth() => Animation.ConstructionBirthSequence();

    private string UpgradeBirth(IReadOnlyCollection<string> properties)
        => Animation.UpgradeBirth(properties);

    public void PlayTimed(string kind, float seconds) => Animation.PlayTimed(kind, seconds);

    public void SetSelected(bool selected) => Selected = selected;

}