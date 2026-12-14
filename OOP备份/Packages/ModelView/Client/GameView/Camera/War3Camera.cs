using Godot;
using ET.Client;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ET.WorldEditor.Game;

[EnableClass]
public sealed class War3Camera
{
    internal readonly EntityRef<War3SceneStateView> _view;
    EntityRef<War3CameraState> _camState;

    War3CameraState Cam
    {
        get
        {
            if (_camState.Entity == null) _camState = _view.Entity.CameraState();
            return _camState.Entity;
        }
    }
    internal EntityRef<CinematicModelCamera> _modelCamera;

    internal Unit UnitById(int id) => id != 0 ? _view.Entity?.UnitById(id) : null;
    internal Node3D _cinematicRoot;

    /// <summary>电影模型镜头是否正在接管（跟随驱动据此让位）。</summary>
    public bool HasCinematicModel => _modelCamera.Entity != null;

    public readonly struct Preset
    {
        public readonly float Aoa;
        public readonly float Fov;
        public readonly float Rotation;
        public readonly float RotationInsert;
        public readonly float RotationDelete;
        public readonly float Distance;
        public readonly float FarZ;
        public readonly float NearZ;
        public readonly float Height;

        public Preset(float Aoa, float Fov, float Rotation, float RotationInsert, float RotationDelete, float Distance, float FarZ, float NearZ, float Height)
        {
            this.Aoa = Aoa;
            this.Fov = Fov;
            this.Rotation = Rotation;
            this.RotationInsert = RotationInsert;
            this.RotationDelete = RotationDelete;
            this.Distance = Distance;
            this.FarZ = FarZ;
            this.NearZ = NearZ;
            this.Height = Height;
        }
    }

    public readonly struct Rates
    {
        public readonly float Aoa;
        public readonly float Fov;
        public readonly float Rotation;
        public readonly float Distance;
        public readonly float Forward;
        public readonly float Strafe;

        public Rates(float Aoa, float Fov, float Rotation, float Distance, float Forward, float Strafe)
        {
            this.Aoa = Aoa;
            this.Fov = Fov;
            this.Rotation = Rotation;
            this.Distance = Distance;
            this.Forward = Forward;
            this.Strafe = Strafe;
        }
    }

    

    [StaticField]
    static readonly Preset[] FallbackPresets =
    {
        new(304f, 70f, 90f, 20f, 160f, 1650f, 5000f, 100f, 0f),
        new(311f, 70f, 90f, 20f, 160f, 1600f, 5000f, 100f, 0f),
        new(318f, 70f, 90f, 20f, 160f, 1500f, 5000f, 100f, 0f),
        new(325f, 70f, 90f, 20f, 160f, 1400f, 5000f, 100f, 0f),
        new(332f, 70f, 90f, 20f, 160f, 1275f, 5000f, 100f, 0f),
        new(339f, 70f, 90f, 20f, 160f, 1100f, 5000f, 100f, 0f),
    };

    // 玩家设置的两个倍率，量程与客户端 GameUserSettings 同源（MinScale/MaxScale）。
    public const float MinScale = 0.5f;
    public const float MaxScale = 4f;

    public static float ClampScale(float value)
        => Math.Clamp(float.IsFinite(value) ? value : 1f, MinScale, MaxScale);

    internal readonly Func<float, float, float> _terrainHeight;

    public Preset[] Presets { get; }
    public Rates CameraRates { get; }
    public int CurrentPreset { get => Cam.CurrentPreset; internal set => Cam.CurrentPreset = value; }
    public Vector3 Target { get => Cam.Target; internal set => Cam.Target = value; }
    public Vector3 Position { get => Cam.Position; internal set => Cam.Position = value; }
    public Vector3 ViewTarget => Cam.SmoothedTarget + ToWorldOffset(_targetNoise.Offset);
    public float FieldOfView { get => Cam.FieldOfView; internal set => Cam.FieldOfView = value; }
    public float NearZ { get => Cam.NearZ; internal set => Cam.NearZ = value; }
    public float FarZ { get => Cam.FarZ; internal set => Cam.FarZ = value; }
    public float ProjectionNearZ => HasScriptedField(7) ? NearZ : NearZ * GameplayProjectionScale;
    public float ProjectionFarZ => MathF.Max(ProjectionNearZ + 1f,
        FarZ * (HasScriptedField(1) ? 1f : GameplayProjectionScale));
    public float HorizontalAngle => Cam.HorizontalAngle;
    public Vector4 Bounds
    {
        get => _view.Entity.CameraState().Bounds;
        set => _view.Entity.CameraState().Bounds = value;
    }

    public Vector4 Margins
    {
        get => _view.Entity.CameraState().Margins;
        set => _view.Entity.CameraState().Margins = value;
    }
    public Vector3 ShakeOffset { get => Cam.ShakeOffset; internal set => Cam.ShakeOffset = value; }

    /// <summary>
    /// 玩家设置里的「游戏镜头距离」。只缩放 6 档预设，不碰脚本写入的相机字段
    /// （脚本距离已是世界单位，再乘倍率会把电影镜头推到景物后面）。
    /// 三处消费点（SnapToPreset / RestorePresetFields / 每帧 Update）统一走 ClampedDistanceScale。
    /// </summary>
    public float DistanceScale
    {
        get => _distanceScale;
        set
        {
            float next = ClampScale(value);
            if (MathF.Abs(_distanceScale - next) < 1e-6f) return;
            _distanceScale = next;
            // 已在回归预设的过渡里（RemoveWhenDone）时，只改终点、不动起点，
            // 免得滑条一拖镜头就跳。
            if (_fieldTransitions.TryGetValue(0, out War3CameraFieldTransition reset) && reset.RemoveWhenDone)
            {
                float current = CurrentFieldValue(0, reset);
                reset.Duration = MathF.Max(0f, reset.Duration - reset.Elapsed);
                reset.Elapsed = 0f;
                reset.Start = current;
                reset.Target = Presets[CurrentPreset].Distance * next;
                _fieldTransitions[0] = reset;
            }
        }
    }

    public float ClampedDistanceScale => ClampScale(_distanceScale);

    /// <summary>
    /// 设置界面改「镜头距离」：玩家命令，立即生效（不等过渡）。
    /// 菜单暂停期间 Update 不跑，只建过渡会让滑条松开后镜头迟一步才动。
    /// </summary>

    public float SmoothingFactor
    {
        get => _smoothingFactor;
        set => _smoothingFactor = float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 10f);
    }

    public Camera3D Camera { get; }

    internal Dictionary<int, War3CameraFieldTransition> _fieldTransitions => Cam.FieldTransitions;
    internal CameraNoise _sourceNoise = new();
    internal CameraNoise _targetNoise = new();
    internal float _horizontalAngle { get => Cam.HorizontalAngle; set => Cam.HorizontalAngle = value; }
    internal float _verticalAngle { get => Cam.VerticalAngle; set => Cam.VerticalAngle = value; }
    internal float _rollAngle { get => Cam.RollAngle; set => Cam.RollAngle = value; }
    internal float _distance { get => Cam.Distance; set => Cam.Distance = value; }
    float _distanceScale { get => Cam.PlayerDistanceScale; set => Cam.PlayerDistanceScale = value; }
    internal float _zOffset { get => Cam.ZOffset; set => Cam.ZOffset = value; }
    float _smoothingFactor { get => Cam.Smoothing; set => Cam.Smoothing = value; }
    internal float _shakeMagnitude, _shakeRemaining, _shakeDuration, _shakeElapsed;
    internal Vector3 _smoothedTarget { get => Cam.SmoothedTarget; set => Cam.SmoothedTarget = value; }
    internal Vector2 _panStart, _panTarget;
    internal float _panDuration, _panElapsed;
    internal bool Panning { get => Cam.Panning; set => Cam.Panning = value; }
    internal bool InsertDown { get => Cam.InsertDown; set => Cam.InsertDown = value; }
    internal bool DeleteDown { get => Cam.DeleteDown; set => Cam.DeleteDown = value; }
    internal int _targetControllerId;
    internal Unit TargetController => UnitById(_targetControllerId);
    internal Vector3? _presentationControllerPosition;
    internal Vector2 TargetControllerOffset { get => Cam.TargetControllerOffset; set => Cam.TargetControllerOffset = value; }
    internal bool InheritOrientation { get => Cam.InheritOrientation; set => Cam.InheritOrientation = value; }
    internal int _orientControllerId;
    internal Unit OrientController => UnitById(_orientControllerId);
    internal Vector2 OrientControllerOffset { get => Cam.OrientControllerOffset; set => Cam.OrientControllerOffset = value; }
    internal Vector3 OrientEye { get => Cam.OrientEye; set => Cam.OrientEye = value; }
    internal int _softFollowControllerId;
    internal Unit SoftFollowController => UnitById(_softFollowControllerId);
    internal Vector3? _softFollowPresentation;
    internal Vector3 SoftFollowGlideFrom { get => Cam.SoftFollowGlideFrom; set => Cam.SoftFollowGlideFrom = value; }
    internal float SoftFollowGlideElapsed { get => Cam.SoftFollowGlideElapsed; set => Cam.SoftFollowGlideElapsed = value; }
    internal float SoftFollowGlideDuration { get => Cam.SoftFollowGlideDuration; set => Cam.SoftFollowGlideDuration = value; }
    internal bool SoftFollowGliding;

    public War3Camera(War3SceneStateView view, Node parent, Func<float, float, float> terrainHeight, MapSource map = null)
    {
        _view = view;
        _terrainHeight = terrainHeight ?? ((_, _) => 0f);
        LoadSettings(map, out Preset[] presets, out Rates rates, out Vector4 margins);
        Presets = presets;
        CameraRates = rates;
        Margins = margins;
        Camera = new Camera3D
        {
            Name = "War3Camera",
            Current = true,
        };
        parent.AddChild(Camera);
        Log.Info($"[CAMERA] 预设距离={string.Join('/', Array.ConvertAll(Presets,
            preset => preset.Distance.ToString("0", CultureInfo.InvariantCulture)))}, "
            + $"AOA={string.Join('/', Array.ConvertAll(Presets,
                preset => preset.Aoa.ToString("0", CultureInfo.InvariantCulture)))}, "
            + $"速率={CameraRates.Forward:0}/{CameraRates.Strafe:0}, "
            + $"边距={Margins.X:0}/{Margins.Y:0}/{Margins.Z:0}/{Margins.W:0}");
    }

    bool HasScriptedField(int field) => _fieldTransitions.TryGetValue(field, out var transition)
        && !transition.RemoveWhenDone;

    float GameplayProjectionScale => _modelCamera.Entity != null || HasScriptedField(0)
        ? 1f : MathF.Max(1f, _distance / MathF.Max(1f, Presets[CurrentPreset].Distance));

    public static void LoadSettings(MapSource map, out Preset[] presets, out Rates rates,
        out Vector4 margins)
    {
        // 客户端按 UI\MiscData.txt 逐层合并（基础库 → War3x → War3Patch → 当前地图），
        // 地图可以覆盖 [Camera]/[CameraRates]/[CameraMargins]。本节生成表已经是前几层
        // 合并后的结果，这里只把**地图自己那层**叠上去。
        Dictionary<string, Dictionary<string, string>> overrides = LoadMapMiscLayers(map);
        Dictionary<string, string> camera = Section(overrides, "Camera");
        Dictionary<string, string> ratesSection = Section(overrides, "CameraRates");
        Dictionary<string, string> marginSection = Section(overrides, "CameraMargins");
        if (camera.Count > 0)
            Log.Info($"[CAMERA] 地图覆盖 [Camera]: {string.Join(", ", camera.Keys)}");

        float[] aoa = ReadArray("Camera.AOA", camera, "AOA");
        float[] fov = ReadArray("Camera.FOV", camera, "FOV");
        float[] rotation = ReadArray("Camera.Rotation", camera, "Rotation");
        float[] distance = ReadArray("Camera.Distance", camera, "Distance");
        float[] farZ = ReadArray("Camera.FarZ", camera, "FarZ");
        float[] nearZ = ReadArray("Camera.NearZ", camera, "NearZ");
        float[] height = ReadArray("Camera.Height", camera, "Height");
        presets = new Preset[6];
        for (int i = 0; i < presets.Length; i++)
        {
            Preset fallback = FallbackPresets[i];
            presets[i] = new Preset(
                ValueAt(aoa, i, fallback.Aoa),
                ValueAt(fov, i, fallback.Fov),
                ValueAt(rotation, i, fallback.Rotation),
                ValueAt(rotation, i + 6, fallback.RotationInsert),
                ValueAt(rotation, i + 12, fallback.RotationDelete),
                MathF.Max(1f, ValueAt(distance, i, fallback.Distance)),
                ValueAt(farZ, i, fallback.FarZ),
                ValueAt(nearZ, i, fallback.NearZ),
                ValueAt(height, i, fallback.Height));
        }

        rates = new Rates(
            ReadFloat("CameraRates.AOA", ratesSection, "AOA", 20f),
            ReadFloat("CameraRates.FOV", ratesSection, "FOV", 20f),
            ReadFloat("CameraRates.Rotation", ratesSection, "Rotation", 30f) * 3f,
            ReadFloat("CameraRates.Distance", ratesSection, "Distance", 1200f),
            ReadFloat("CameraRates.Forward", ratesSection, "Forward", 3000f),
            ReadFloat("CameraRates.Strafe", ratesSection, "Strafe", 3000f));
        margins = new Vector4(
            MathF.Max(0f, ReadFloat("CameraMargins.left", marginSection, "left", 4f)) * 128f,
            MathF.Max(0f, ReadFloat("CameraMargins.right", marginSection, "right", 4f)) * 128f,
            MathF.Max(0f, ReadFloat("CameraMargins.top", marginSection, "top", 2f)) * 128f,
            MathF.Max(0f, ReadFloat("CameraMargins.bottom", marginSection, "bottom", 2f)) * 128f);
    }

    /// <summary>
    /// 肖像/长按头像跟随：喂渲染插值样本（仿真坐标 20Hz 直接喂镜头就是「一帧一跳」）。
    /// 与 SetTargetController 同一个字段，只是多了表现层坐标。
    /// </summary>

    public bool HasSoftFollowController => _softFollowControllerId != 0;

    internal static float CurrentFieldValue(int field, War3CameraFieldTransition transition)
    {
        if (transition.Duration <= 0f) return transition.Target;
        float ratio = Math.Clamp(transition.Elapsed / transition.Duration, 0f, 1f);
        return InterpolateField(field, transition.Start, transition.Target, ratio);
    }

    static float InterpolateField(int field, float start, float target, float ratio)
    {
        ratio = Math.Clamp(ratio, 0f, 1f);
        float delta = field is 2 or 4 or 5 or 9
            ? MathF.IEEERemainder(target - start, 360f)
            : target - start;
        return start + delta * ratio;
    }

    internal static float ClampTargetAxis(float value, float min, float max,
        float negativeMargin, float positiveMargin)
        => Math.Clamp(value, min - MathF.Max(0f, negativeMargin),
            max + MathF.Max(0f, positiveMargin));

    internal static Vector3 ToWorldOffset(Vector3 client)
        => new(-client.X, client.Z, client.Y);

    public static Vector3 SmoothTarget(Vector3 previous, Vector3 target, float factor,
        float deltaTime)
    {
        if (deltaTime <= 0f) return factor <= 0f ? target : previous;
        float distance = previous.DistanceTo(target);
        if (distance > 1000f) return target;
        float frameAdjustment = MathF.Pow(Math.Min(1f, 10f * deltaTime), 1.5f);
        float blend = Math.Min(1f, MathF.Pow(distance / 1000f, factor) * 0.8f
            + 0.15f + frameAdjustment);
        return target * blend + previous * (1f - blend);
    }

    internal static float ApplyAtRate(float oldValue, float newValue, float rate, float deltaTime)
    {
        float maxDelta = rate * deltaTime;
        float delta = newValue - oldValue;
        return MathF.Abs(delta) <= maxDelta ? newValue
            : oldValue + MathF.CopySign(maxDelta, delta);
    }

    internal static float ApplyAtRateAngle(float oldValue, float newValue, float rate, float deltaTime)
    {
        const float twoPi = MathF.PI * 2f;
        float delta = MathF.IEEERemainder(newValue - oldValue, twoPi);
        float maxDelta = rate * deltaTime;
        if (MathF.Abs(delta) <= maxDelta) return newValue;
        return MathF.IEEERemainder(oldValue + MathF.CopySign(maxDelta, delta), twoPi);
    }

    internal const int MaxScriptCameraField = 9;
    const float ImmediateDurationEpsilon = 0.001f;
    internal const float NoiseMagnitudeFloor = 2.0000000233721948e-07f;
    internal const float TerrainCollisionClearance = 32f;
    internal float _localPitch { get => Cam.LocalPitch; set => Cam.LocalPitch = value; }
    internal float _localYaw { get => Cam.LocalYaw; set => Cam.LocalYaw = value; }

    internal static float ScriptDuration(float duration)
    {
        float magnitude = MathF.Abs(duration);
        if (!float.IsFinite(magnitude)) return 0f;
        return magnitude < ImmediateDurationEpsilon ? 0f : magnitude;
    }

    internal static float DegreesToRadians(float degrees) => degrees * (MathF.PI / 180f);
    internal static float RadiansToDegrees(float radians) => radians * (180f / MathF.PI);

    // 取值顺序：地图覆盖层（若有）→ 构建期生成的 UIMiscData 表（基础库→War3x→War3Patch 的合并结果）。
    static string RawText(string generatedKey, Dictionary<string, string> section, string key)
    {
        if (section != null && section.TryGetValue(key, out string overridden)
            && !string.IsNullOrWhiteSpace(overridden)) return overridden;
        return GeneratedTexts.TryGet("UIMiscData", generatedKey, out string value) ? value : null;
    }

    static float ReadFloat(string generatedKey, Dictionary<string, string> section, string key,
        float fallback)
    {
        string value = RawText(generatedKey, section, key);
        if (value == null) return fallback;
        int comma = value.IndexOf(',');
        if (comma >= 0) value = value[..comma];
        return float.TryParse(value.Trim(), NumberStyles.Float,
            CultureInfo.InvariantCulture, out float parsed)
            && float.IsFinite(parsed) ? parsed : fallback;
    }

    static float[] ReadArray(string generatedKey, Dictionary<string, string> section, string key)
    {
        string value = RawText(generatedKey, section, key);
        if (value == null) return Array.Empty<float>();
        string[] parts = value.Split(',');
        var result = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            result[i] = float.TryParse(parts[i].Trim(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out float parsed) ? parsed : float.NaN;
        return result;
    }

    static Dictionary<string, string> Section(
        Dictionary<string, Dictionary<string, string>> sections, string name)
        => sections.TryGetValue(name, out Dictionary<string, string> fields)
            ? fields : EmptySection;

    [StaticField]
    static readonly Dictionary<string, string> EmptySection = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 地图自己那层 MiscData。客户端用同一份 INI 的 [Camera] 段覆盖全局设置；
    /// 地图里的写法有两种：直接的 UI\\MiscData.txt（客户端走的路径），
    /// 以及世界编辑器导出的 war3mapMisc.txt（同一份内容的常规名字）。
    /// 低 → 高按 war3mapMisc → UI/MiscData 合并，与客户端「地图层最高」一致。
    /// </summary>
    static Dictionary<string, Dictionary<string, string>> LoadMapMiscLayers(MapSource map)
    {
        var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (map?.Package == null) return sections;
        MergeIni(sections, map.Package.ReadMapFile("war3mapMisc.txt"));
        MergeIni(sections, map.Package.ReadMapFile("UI/MiscData.txt"));
        return sections;
    }

    static void MergeIni(Dictionary<string, Dictionary<string, string>> sections, byte[] data)
    {
        if (data == null || data.Length == 0) return;
        string text = System.Text.Encoding.UTF8.GetString(data);
        Dictionary<string, string> current = null;
        foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                string name = line[1..^1].Trim();
                if (!sections.TryGetValue(name, out current))
                    sections[name] = current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                continue;
            }
            if (current == null || line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith(';'))
                continue;
            int equals = line.IndexOf('=');
            if (equals <= 0) continue;
            current[line[..equals].Trim()] = line[(equals + 1)..].Trim();
        }
    }

    static float ValueAt(float[] values, int index, float fallback)
        => index >= 0 && index < values.Length && float.IsFinite(values[index])
            ? values[index] : fallback;

internal struct CameraNoise
    {
        public float Magnitude, Velocity, Phase;
        public bool VerticalOnly;
        public Vector3 Offset;

        public void Step(float deltaTime)
        {
            if (Magnitude <= 0f)
            {
                Offset = new Vector3();
                return;
            }
            Phase = (Phase + Math.Max(0f, deltaTime) * Velocity / Math.Max(1f, Magnitude))
                % (2f * MathF.PI);
            Offset = new Vector3(
                VerticalOnly ? 0f : MathF.Sin(Phase),
                VerticalOnly ? 0f : MathF.Sin(Phase * 2f),
                MathF.Sin(Phase * 3f)) * Magnitude;
        }
    }
}