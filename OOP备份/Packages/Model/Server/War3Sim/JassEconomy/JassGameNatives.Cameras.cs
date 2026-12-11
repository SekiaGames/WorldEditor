using System;
using System.Collections.Generic;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    bool _forceCinematicSubtitles;

    public bool SetCinematicCamera(string model)
    {
        if (CameraScene == null) return false;
        CameraScene.SetWar3CameraCinematic(model);
        return true;
    }

    public void CameraSetSmoothingFactor(float value)
    {
        float factor = float.IsNaN(value) ? 0 : Math.Clamp(value, 0, 10);
        if (CameraScene != null) CameraScene.SetWar3CameraSmoothingFactor(factor);
    }

    public void SetCameraPosition(float x, float y) => CameraScene.SetWar3CameraTargetFromScript(x, y);

    public void SetCameraQuickPosition(float x, float y) => CameraScene.SetWar3CameraQuickPosition(x, y);

    public void SetCameraRotateMode(float x, float y, float sweepRadians, float duration)
    {
        CameraScene.SetWar3CameraTargetFromScript(x, y);
        CameraScene.SetWar3CameraField(5, CameraScene.War3CameraField(5) + sweepRadians * 180f / MathF.PI,
            Math.Max(0, duration));
    }

    public void SetCameraBounds(float bottomLeftX, float bottomLeftY, float topRightX,
        float topRightY, float topLeftX, float topLeftY, float bottomRightX, float bottomRightY)
    {
        if (CameraScene == null) return;
        float[] xs = { bottomLeftX, topRightX, topLeftX, bottomRightX };
        float[] ys = { bottomLeftY, topRightY, topLeftY, bottomRightY };
        CameraScene.SetWar3CameraBounds(xs.Min(), ys.Min(), xs.Max(), ys.Max());
    }

    public void StopCamera() => CameraScene.StopWar3Camera();

    public void ResetToGameCamera(float duration) => CameraScene.ResetWar3CameraToGame(duration);

    public void PanCameraTo(float x, float y)
    {
        CameraScene.PanWar3Camera(x, y, 0);
        CameraScene.SetWar3CameraField(6, 0, 0);
    }

    public void PanCameraToTimed(float x, float y, float duration)
    {
        CameraScene.PanWar3Camera(x, y, duration);
        CameraScene.SetWar3CameraField(6, 0, duration);
    }

    public void PanCameraToWithZ(float x, float y, float zOffset)
    {
        CameraScene.PanWar3Camera(x, y, 0);
        CameraScene.SetWar3CameraField(6, zOffset, 0);
    }

    public void PanCameraToTimedWithZ(float x, float y, float zOffset, float duration)
    {
        CameraScene.PanWar3Camera(x, y, duration);
        CameraScene.SetWar3CameraField(6, zOffset, duration);
    }

    public void SetCameraField(int field, float value, float duration) =>
        CameraScene.SetWar3CameraField(field, value, duration);

    public void AdjustCameraField(int field, float delta, float duration) =>
        CameraScene.SetWar3CameraField(field, CameraScene.War3CameraField(field) + delta, duration);

    public float GetCameraField(int field)
    {
        float value = CameraScene?.War3CameraField(field) ?? 0;
        if (field is (>= 2 and <= 5) or 9)
            return WrapCameraAngle(value * MathF.PI / 180f);
        return value;
    }

    public void SetCameraTargetController(UnitLegacy unit, float xOffset, float yOffset,
        bool inheritOrientation) =>
        CameraScene.SetWar3CameraTargetController(unit, xOffset, yOffset, inheritOrientation);

    public void SetCameraOrientController(UnitLegacy unit, float xOffset, float yOffset) =>
        CameraScene.SetWar3CameraOrientController(unit, xOffset, yOffset);

    public CameraSetupRef CreateCameraSetup() => War3EnvironmentHandleOps.Create<CameraSetupRef>(World);

    public void CameraSetupSetField(CameraSetupRef setup, int field, float value,
        float duration)
    {
        if (setup == null || field is < 0 or > 7 || !float.IsFinite(value)) return;
        setup.Fields[field] = value;
        setup.FieldDurations[field] = CameraDuration(duration);
    }

    public float CameraSetupGetField(CameraSetupRef setup, int field) =>
        setup?.Fields.GetValueOrDefault(field) ?? 0f;

    public void CameraSetupSetDestPosition(CameraSetupRef setup, float x, float y,
        float duration)
    {
        if (setup == null) return;
        setup.X = x;
        setup.Y = y;
        setup.PanDuration = CameraDuration(duration);
    }

    public Vec2 CameraSetupGetDestPositionLoc(CameraSetupRef setup) =>
        setup == null ? default : new Vec2(setup.X, setup.Y);

    public float CameraSetupGetDestPositionX(CameraSetupRef setup) => setup?.X ?? 0f;

    public float CameraSetupGetDestPositionY(CameraSetupRef setup) => setup?.Y ?? 0f;

    public void CameraSetupApply(CameraSetupRef setup, bool doPan, bool doPanZ)
    {
        ApplyCameraSetup(setup, doPan, doPanZ ? null : 0f);
    }

    public void CameraSetupApplyWithZ(CameraSetupRef setup, float zOffset) =>
        ApplyCameraSetup(setup, true, null, zOffset);

    public void CameraSetupApplyForceDuration(CameraSetupRef setup, bool doPan,
        float forceDuration) =>
        ApplyCameraSetup(setup, doPan, forceDuration);

    public void CameraSetupApplyForceDurationWithZ(CameraSetupRef setup, float zOffset,
        float forceDuration) =>
        ApplyCameraSetup(setup, true, forceDuration, zOffset);

    public void BlzCameraSetupSetLabel(CameraSetupRef setup, string label)
    {
        if (setup != null) setup.Label = label ?? "";
    }

    public string BlzCameraSetupGetLabel(CameraSetupRef setup) => setup?.Label ?? "";

    public void BlzCameraSetFov(float fov) => CameraScene.SetWar3CameraField(3, fov, 0);

    public float BlzCameraGetFov() => CameraScene?.War3CameraField(3) ?? 0f;

    public void BlzCameraSetBorders(float minX, float minY, float maxX, float maxY) =>
        CameraScene.SetWar3CameraBounds(minX, minY, maxX, maxY);

    public void BlzCameraSetShake(float magnitude, float duration) =>
        CameraScene.ShakeWar3Camera(magnitude, duration);

    public float GetCameraTargetPositionX() => CameraScene.War3CameraTarget().X;

    public float GetCameraTargetPositionY() => CameraScene.War3CameraTarget().Y;

    public float GetCameraTargetPositionZ() => CameraScene.War3CameraTarget().Z;

    public Vec2 GetCameraTargetPositionLoc() =>
        CameraScene == null ? default : new Vec2(CameraScene.War3CameraTarget().X, CameraScene.War3CameraTarget().Y);

    public float GetCameraEyePositionX() => CameraScene.War3CameraPosition().X;

    public float GetCameraEyePositionY() => CameraScene.War3CameraPosition().Y;

    public float GetCameraEyePositionZ() => CameraScene.War3CameraPosition().Z;

    public Vec2 GetCameraEyePositionLoc() =>
        CameraScene == null ? default : new Vec2(CameraScene.War3CameraPosition().X, CameraScene.War3CameraPosition().Y);

    public void ForceCinematicSubtitles(bool force) => _forceCinematicSubtitles = force;

    public bool ForceCinematicSubtitlesValue => _forceCinematicSubtitles;

    static float CameraDuration(float duration)
    {
        if (!float.IsFinite(duration)) return 0f;
        float magnitude = MathF.Abs(duration);
        return magnitude < 0.001f ? 0f : magnitude;
    }

    static float WrapCameraAngle(float radians)
    {
        const float TwoPi = MathF.PI * 2f;
        if (!(radians < 0f || radians > TwoPi)) return radians;
        return radians - TwoPi * MathF.Floor(radians / TwoPi);
    }

    void ApplyCameraSetup(CameraSetupRef setup, bool doPan, float? forceDuration,
        float? zOffset = null)
    {
        if (setup == null || CameraScene == null) return;
        foreach ((int field, float value) in setup.Fields)
            CameraScene.SetWar3CameraField(field, field == 6 && zOffset.HasValue ? zOffset.Value : value,
                CameraDuration(forceDuration ?? setup.FieldDurations.GetValueOrDefault(field)));
        if (doPan)
            CameraScene.PanWar3Camera(setup.X, setup.Y,
                CameraDuration(forceDuration ?? setup.PanDuration));
    }
}