using System;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{

[ChildOf(typeof(War3DestructableRegistry))]
    public sealed class DestructableRef : Entity, IAwake
    {
        public int CreationNumber = -1;
        public int TypeId;
        public string TypeCode = "";
        public string Name = "";
        public Vec2 Position { get; set; }
        public float Facing;
        public float Life = 1;
        public float MaxLife = 1;
        public bool Removed;
        public bool Invulnerable;
        public bool DeathProcessed;
        public bool Blighted;
        public string PathTex = "";
        public string TargType = "";
        public War3Formats.PathingOverlay PathingOverlay;
        public War3Formats.PathingOverlay AlivePathingOverlay;
        public bool RallyRemoved => Removed;

        public float Radius =>
            (AlivePathingOverlay ?? PathingOverlay)?.Texture is { } texture
                ? texture.Width * 16f : 0f;
    }

    internal static Vec2 DestructableContactPoint(DestructableRef target, Vec2 source)
    {
        var overlay = target.AlivePathingOverlay ?? target.PathingOverlay;
        if (overlay?.Texture is not { } texture) return target.Position;
        float angle = War3Formats.PathingOverlayRotation.TextureDegrees(overlay.RotationDegrees,
            overlay.UseBuildingRotation) * MathF.PI / 180;
        float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
        Vec2 delta = source - new Vec2(overlay.X, overlay.Y);
        float x = Math.Clamp(delta.X * cos + delta.Y * sin, -texture.Width * 16, texture.Width * 16);
        float y = Math.Clamp(-delta.X * sin + delta.Y * cos, -texture.Height * 16, texture.Height * 16);
        return new Vec2(overlay.X + x * cos - y * sin, overlay.Y + x * sin + y * cos);
    }
}