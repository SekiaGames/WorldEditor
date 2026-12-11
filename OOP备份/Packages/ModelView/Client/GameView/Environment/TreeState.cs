using Godot;
using System;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

[EnableClass]
public sealed class TreeState : ET.War3RallyTreeWidget
{
    public Node3D Node;
    public AnimationPlayer Animator;
    public Vector3 Position;
    public string Id;
    public int CreationNumber = -1;
    int ET.War3RallyTreeWidget.CreationNumber => CreationNumber;
    public bool Blighted { get; private set; }
    public bool Dead => _deathStarted;

    private const string DeathSequence = "death";
    private string _playingDeath;
    private bool _deathStarted;
    private readonly Dictionary<(MeshInstance3D Mesh, int Surface), string> _baseTexturePaths = new();

    public void SetBlighted(bool blighted)
    {
        if (Blighted == blighted) return;
        Blighted = blighted;
        ApplyBlightedTextures(Node, blighted, _baseTexturePaths);
    }

    private static void ApplyBlightedTextures(Node3D root, bool blighted,
        Dictionary<(MeshInstance3D Mesh, int Surface), string> basePaths)
    {
        if (root == null) return;
        foreach (Node node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D mesh || mesh.Mesh == null) continue;
            for (int surface = 0; surface < Math.Min(mesh.Mesh.GetSurfaceCount(), mesh.GetSurfaceOverrideMaterialCount()); surface++)
            {
                Material material = mesh.MaterialOverride
                    ?? mesh.GetSurfaceOverrideMaterial(surface)
                    ?? mesh.Mesh.SurfaceGetMaterial(surface);
                if (material is not ShaderMaterial shader) continue;
                if (!shader.GetShaderParameter("use_base_texture").AsBool()) continue;
                var key = (mesh, surface);
                if (!basePaths.TryGetValue(key, out string original))
                {
                    original = shader.GetShaderParameter("base_texture").As<Texture2D>()?.ResourcePath ?? "";
                    basePaths[key] = original;
                }
                if (original.Length == 0) continue;
                Texture2D texture = blighted ? BlightedTexture(original) : Assets.LoadTexture(original);
                if (texture == null) continue;
                ShaderMaterial copy = (ShaderMaterial)shader.Duplicate();
                copy.SetShaderParameter("base_texture", texture);
                if (mesh.MaterialOverride != null && mesh.MaterialOverride == material) mesh.MaterialOverride = copy;
                else mesh.SetSurfaceOverrideMaterial(surface, copy);
            }
        }
    }

    private static Texture2D BlightedTexture(string path)
    {
        int dot = path.LastIndexOf('.');
        int slash = path.LastIndexOf('/');
        if (dot <= slash) return null;
        string blightedPath = path[..dot] + "Blight.png";
        return ResourceLoader.Exists(blightedPath) ? Assets.LoadTexture(blightedPath) : null;
    }

    public void PlayDeath()
    {
        if (_deathStarted) return;
        _deathStarted = true;
        string clip = ResolveDeathSequence(Animator);
        if (clip == null) return;
        Animator.Play(clip);
        Animator.AnimationFinished += OnAnimationFinished;
        _playingDeath = clip;
    }

    public void PlayStand()
    {
        _deathStarted = false;
        _playingDeath = null;
        Animator?.Play("stand");
    }

    public void HoldDeathPose()
    {
        _deathStarted = true;
        HoldDeathPose(Animator);
    }

    private void OnAnimationFinished(StringName animation)
    {
        if (!animation.ToString().Equals(_playingDeath, StringComparison.Ordinal)) return;
        Animator.AnimationFinished -= OnAnimationFinished;
        FreezeDeathPose(Animator, _playingDeath);
    }

    public static AnimationPlayer ResolveAnimator(Node node)
    {
        if (node.FindChild("AnimationTree", true, false) is AnimationTree tree) tree.Active = false;
        return node.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
    }

    public static void HoldDeathPose(AnimationPlayer animator)
    {
        string clip = ResolveDeathSequence(animator);
        if (clip == null) return;
        animator.Play(clip);
        FreezeDeathPose(animator, clip);
    }

    private static string ResolveDeathSequence(AnimationPlayer animator)
    {
        if (animator == null) return null;
        foreach (string name in animator.GetAnimationList())
        {
            if (name.Equals(DeathSequence, StringComparison.OrdinalIgnoreCase)) return name;
        }
        return null;
    }

    private static void FreezeDeathPose(AnimationPlayer animator, string clip)
    {
        Animation animation = animator.GetAnimation(clip);
        if (animation == null) return;
        animator.Seek(animation.Length, true);
        animator.Pause();
    }
}
