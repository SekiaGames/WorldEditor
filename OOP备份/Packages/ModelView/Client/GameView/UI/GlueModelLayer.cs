using Godot;
using System;

namespace ET.WorldEditor.Game.UI;

[EnableClass]
public sealed class GlueModelLayer
{
    [StaticField]
    public static readonly string SkirmishBackground = "res://res/FirstScreen/FirstScreen.tscn";

    [StaticField]
    static readonly SceneLight GlueLight = new(
        new Vector3(1f, 0f, 0f), Vector3.One, 0.62f, Vector3.One, 0.22f);

    readonly SubViewport _viewport;
    readonly Camera3D _camera;
    readonly Node3D _target;
    readonly Skeleton3D _skeleton;
    readonly int[] _billboardBones = Array.Empty<int>();

    public GlueModelLayer(Node parent, string modelPath)
    {
        _viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        parent.AddChild(_viewport);
        PackedScene scene = GD.Load<PackedScene>(modelPath);
        Node3D model = scene.Instantiate<Node3D>();
        _viewport.AddChild(model);
        _camera = model.GetNodeOrNull<Camera3D>("camera0");
        _target = model.GetNodeOrNull<Node3D>("camera0_target");
        var skeletons = model.FindChildren("*", "Skeleton3D", true, false);
        _skeleton = skeletons.Count > 0 ? skeletons[0] as Skeleton3D : null;
        if (_skeleton != null && model.HasMeta("war3_billboard_bones"))
        {
            _billboardBones = ResolveBones(_skeleton, model.GetMeta("war3_billboard_bones").AsString());
        }
        if (_camera != null)
        {
            _camera.Current = true;
        }
        ModelLightRig.Apply(model, GlueLight);
        ExtendOcean(model);
        ClearFogOfWar(model);
        if (_camera != null)
        {
            ScheduleFarPlane(model);
        }
    }

    static void ClearFogOfWar(Node3D model)
    {
        if (!model.IsInsideTree())
        {
            model.TreeEntered += () => ClearFogOfWar(model);
            return;
        }
        foreach (Node child in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (child is not MeshInstance3D mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceOverrideMaterialCount(); surface++)
            {
                if (mesh.GetSurfaceOverrideMaterial(surface) is ShaderMaterial material)
                    material.SetShaderParameter("fog_of_war_enable", 0f);
            }
        }
    }

    const float OceanTranslationX = 120f;

    static void ExtendOcean(Node3D model)
    {
        foreach (Node child in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var instance = (MeshInstance3D)child;
            if (instance.Mesh is not ArrayMesh source) continue;
            var material = instance.GetSurfaceOverrideMaterial(0) as ShaderMaterial;
            if (material == null) continue;
            var texture = material.GetShaderParameter("base_texture").As<Texture2D>();
            if (texture == null || !texture.ResourcePath.Contains("ocean", StringComparison.OrdinalIgnoreCase)) continue;

            float nearEdge = float.MinValue;
            var copy = new ArrayMesh();
            for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
            {
                Godot.Collections.Array arrays = source.SurfaceGetArrays(surface);
                Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = new Vector3(vertices[i].X + OceanTranslationX, vertices[i].Y, vertices[i].Z);
                    nearEdge = MathF.Max(nearEdge, vertices[i].X);
                }
                arrays[(int)Mesh.ArrayType.Vertex] = vertices;
                copy.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(surface), arrays);
                copy.SurfaceSetMaterial(surface, source.SurfaceGetMaterial(surface));
            }
            instance.Mesh = copy;
            Log.Info($"[GLUE] 海面 X 平移 {OceanTranslationX:0.#}，新近边 {nearEdge:0.#}");
        }
    }

    void ScheduleFarPlane(Node3D model)
    {
        if (!model.IsInsideTree())
        {
            model.Ready += () => ScheduleFarPlane(model);
            return;
        }
        Callable next = Callable.From(() => ExtendFarPlane(model, _camera));
        model.GetTree().Connect(SceneTree.SignalName.ProcessFrame, next,
            (uint)GodotObject.ConnectFlags.OneShot);
    }

    static void ExtendFarPlane(Node3D model, Camera3D camera)
    {
        Aabb bounds = new();
        bool hasBounds = false;
        foreach (Node child in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            Aabb box = ((MeshInstance3D)child).GlobalTransform * ((MeshInstance3D)child).GetAabb();
            bounds = hasBounds ? bounds.Merge(box) : box;
            hasBounds = true;
        }
        if (!hasBounds) return;
        Vector3 eye = camera.GlobalPosition;
        float reach = Math.Max(eye.DistanceTo(bounds.Position), eye.DistanceTo(bounds.End));
        camera.Far = Math.Max(camera.Far, reach + 1000f);
    }

    public Texture2D Texture => _viewport.GetTexture();

    public void Resize(Vector2I size)
    {
        if (size.X <= 0 || size.Y <= 0 || _viewport.Size == size) return;
        _viewport.Size = size;
    }

    static int[] ResolveBones(Skeleton3D skeleton, string names)
    {
        string[] parts = names.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var bones = new int[parts.Length];
        int count = 0;
        foreach (string part in parts)
        {
            int bone = skeleton.FindBone(part.Trim());
            if (bone >= 0)
            {
                bones[count++] = bone;
            }
        }
        return count == bones.Length ? bones : bones[..count];
    }

    public void ApplyBillboards()
    {
        if (_skeleton == null || _camera == null) return;
        Basis facing = _camera.GlobalBasis.Orthonormalized();
        foreach (int bone in _billboardBones)
        {
            Transform3D pose = _skeleton.GetBoneGlobalPose(bone);
            Basis local = new Basis(_skeleton.GetBonePoseRotation(bone));
#pragma warning disable CS0618
            _skeleton.SetBoneGlobalPoseOverride(bone, new Transform3D(facing * local, pose.Origin), 1f, true);
#pragma warning restore CS0618
        }
    }

    public void FollowCameraTarget()
    {
        if (_camera == null || _target == null) return;
        Vector3 goal = _target.GlobalPosition;
        if (_camera.GlobalPosition.DistanceSquaredTo(goal) < 1f) return;
        _camera.LookAt(goal, Vector3.Up);
    }
}
