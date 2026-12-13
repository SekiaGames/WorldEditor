using Godot;
using ET.Client;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ET.WorldEditor.Game;

[EnableClass]
public sealed class War3Camera
{
    private readonly EntityRef<War3SceneStateView> _view;
    EntityRef<War3CameraState> _camState;

    War3CameraState Cam
    {
        get
        {
            if (_camState.Entity == null) _camState = _view.Entity.CameraState();
            return _camState.Entity;
        }
    }
    EntityRef<CinematicModelCamera> _modelCamera;
    Node3D _cinematicRoot;

    public bool SetCinematicModel(Node3D modelRoot)
    {
        if (modelRoot == null) return false;
        var model = _view.Entity.AddChild<CinematicModelCamera, Node3D>(modelRoot);
        if (!model.Valid)
        {
            model.Dispose();
            modelRoot.Free();
            Log.Warning("[CAMERA] 电影镜头模型缺 camera0 / camera0_target 节点");
            return false;
        }

        ReleaseCinematicModel();
        modelRoot.Visible = false;
        Camera.GetParent()?.AddChild(modelRoot);
        Panning = false;
        ClearTargetController();
        ClearOrientController();
        ClearSoftFollowController();
        _modelCamera = model;
        _cinematicRoot = modelRoot;
        return true;
    }

    private void ReleaseCinematicModel()
    {
        _modelCamera.Entity?.Dispose();
        _modelCamera = default;
        if (_cinematicRoot != null && GodotObject.IsInstanceValid(_cinematicRoot)) _cinematicRoot.QueueFree();
        _cinematicRoot = null;
    }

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

    readonly Func<float, float, float> _terrainHeight;

    public Preset[] Presets { get; }
    public Rates CameraRates { get; }
    public int CurrentPreset { get => Cam.CurrentPreset; private set => Cam.CurrentPreset = value; }
    public Vector3 Target { get => Cam.Target; private set => Cam.Target = value; }
    public Vector3 Position { get => Cam.Position; private set => Cam.Position = value; }
    public Vector3 ViewTarget => Cam.SmoothedTarget + ToWorldOffset(_targetNoise.Offset);
    public float FieldOfView { get => Cam.FieldOfView; private set => Cam.FieldOfView = value; }
    public float NearZ { get => Cam.NearZ; private set => Cam.NearZ = value; }
    public float FarZ { get => Cam.FarZ; private set => Cam.FarZ = value; }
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
    public Vector3 ShakeOffset { get => Cam.ShakeOffset; private set => Cam.ShakeOffset = value; }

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
    public void SetPlayerDistanceScale(float value)
    {
        float previous = ClampedDistanceScale;
        DistanceScale = value;
        if (MathF.Abs(previous - ClampedDistanceScale) < 1e-6f) return;
        float distance = MathF.Max(1f, Presets[CurrentPreset].Distance * ClampedDistanceScale);
        _fieldTransitions.Remove(0);
        _distance = distance;
        UpdateTargetHeight();
        UpdatePose();
        Log.Info($"[CAMERA] 距离倍率 {ClampedDistanceScale:0.###} → 第{CurrentPreset + 1}档 "
            + $"{Presets[CurrentPreset].Distance:0} × {ClampedDistanceScale:0.###} = {_distance:0}");
    }

    public float SmoothingFactor
    {
        get => _smoothingFactor;
        set => _smoothingFactor = float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 10f);
    }

    public Camera3D Camera { get; }

    Dictionary<int, War3CameraFieldTransition> _fieldTransitions => Cam.FieldTransitions;
    CameraNoise _sourceNoise = new();
    CameraNoise _targetNoise = new();
    float _horizontalAngle { get => Cam.HorizontalAngle; set => Cam.HorizontalAngle = value; }
    float _verticalAngle { get => Cam.VerticalAngle; set => Cam.VerticalAngle = value; }
    float _rollAngle { get => Cam.RollAngle; set => Cam.RollAngle = value; }
    float _distance { get => Cam.Distance; set => Cam.Distance = value; }
    float _distanceScale { get => Cam.PlayerDistanceScale; set => Cam.PlayerDistanceScale = value; }
    float _zOffset { get => Cam.ZOffset; set => Cam.ZOffset = value; }
    float _smoothingFactor { get => Cam.Smoothing; set => Cam.Smoothing = value; }
    float _shakeMagnitude, _shakeRemaining, _shakeDuration, _shakeElapsed;
    Vector3 _smoothedTarget { get => Cam.SmoothedTarget; set => Cam.SmoothedTarget = value; }
    Vector2 _panStart, _panTarget;
    float _panDuration, _panElapsed;
    bool Panning { get => Cam.Panning; set => Cam.Panning = value; }
    bool InsertDown { get => Cam.InsertDown; set => Cam.InsertDown = value; }
    bool DeleteDown { get => Cam.DeleteDown; set => Cam.DeleteDown = value; }
    Unit _targetController;
    Vector3? _presentationControllerPosition;
    Vector2 TargetControllerOffset { get => Cam.TargetControllerOffset; set => Cam.TargetControllerOffset = value; }
    bool InheritOrientation { get => Cam.InheritOrientation; set => Cam.InheritOrientation = value; }
    Unit _orientController;
    Vector2 OrientControllerOffset { get => Cam.OrientControllerOffset; set => Cam.OrientControllerOffset = value; }
    Vector3 OrientEye { get => Cam.OrientEye; set => Cam.OrientEye = value; }
    Unit _softFollowController;
    Vector3? _softFollowPresentation;
    Vector3 SoftFollowGlideFrom { get => Cam.SoftFollowGlideFrom; set => Cam.SoftFollowGlideFrom = value; }
    float SoftFollowGlideElapsed { get => Cam.SoftFollowGlideElapsed; set => Cam.SoftFollowGlideElapsed = value; }
    float SoftFollowGlideDuration { get => Cam.SoftFollowGlideDuration; set => Cam.SoftFollowGlideDuration = value; }
    bool SoftFollowGliding;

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
        SnapToPreset();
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

    public void SetBounds(float minX, float minZ, float maxX, float maxZ)
    {
        Bounds = new Vector4(MathF.Min(minX, maxX), MathF.Min(minZ, maxZ),
            MathF.Max(minX, maxX), MathF.Max(minZ, maxZ));
        ClampTarget();
    }

    public void Focus(Vector3 point)
    {
        SetTarget(point.X, point.Z);
    }

    public void SetTarget(float x, float z)
    {
        ReleaseCinematicModel();
        Panning = false;
        _targetController = null;
        _orientController = null;
        _softFollowController = null;
        InheritOrientation = false;
        Target = new Vector3(x, Target.Y, z);
        ClampTarget();
        UpdateTargetHeight();
        _smoothedTarget = Target;
        UpdatePose();
    }

    public void PanTo(float x, float z, float duration)
    {
        ReleaseCinematicModel();
        Panning = false;
        _targetController = null;
        _orientController = null;
        InheritOrientation = false;
        float seconds = ScriptDuration(duration);
        if (seconds <= 0f)
        {
            SetTarget(x, z);
            return;
        }
        _panStart = new Vector2(Target.X, Target.Z);
        _panTarget = new Vector2(x, z);
        _panDuration = seconds;
        _panElapsed = 0f;
        Panning = true;
    }

    public void Stop()
    {
        ReleaseCinematicModel();
        Panning = false;
        int[] fields = System.Linq.Enumerable.ToArray(_fieldTransitions.Keys);
        foreach (int field in fields)
        {
            War3CameraFieldTransition transition = _fieldTransitions[field];
            transition.Start = transition.Target = CurrentFieldValue(field, transition);
            transition.Duration = transition.Elapsed = 0f;
            transition.RemoveWhenDone = false;
            _fieldTransitions[field] = transition;
        }
    }

    public void SetTargetController(Unit unit, float xOffset, float zOffset,
        bool inheritOrientation = false)
    {
        if (unit == null || !unit.SimAlive) return;
        ReleaseCinematicModel();
        Panning = false;
        _softFollowController = null;
        _orientController = null;
        _targetController = unit;
        _presentationControllerPosition = null;
        TargetControllerOffset = new Vector2(xOffset, zOffset);
        InheritOrientation = inheritOrientation;
    }

    public void ClearTargetController()
    {
        _targetController = null;
        _presentationControllerPosition = null;
        InheritOrientation = false;
    }

    /// <summary>
    /// 肖像/长按头像跟随：喂渲染插值样本（仿真坐标 20Hz 直接喂镜头就是「一帧一跳」）。
    /// 与 SetTargetController 同一个字段，只是多了表现层坐标。
    /// </summary>
    public void SetPresentationTargetController(Unit unit, Vector3 presentationPosition)
    {
        SetTargetController(unit, 0f, 0f);
        if (ReferenceEquals(_targetController, unit)) _presentationControllerPosition = presentationPosition;
    }

    public void SetOrientController(Unit unit, float xOffset, float zOffset)
    {
        if (unit == null || !unit.SimAlive) return;
        ReleaseCinematicModel();
        Panning = false;
        _targetController = null;
        InheritOrientation = false;
        _orientController = unit;
        OrientControllerOffset = new Vector2(xOffset, zOffset);
        OrientEye = Position - ToWorldOffset(ShakeOffset)
            - ToWorldOffset(_sourceNoise.Offset);
    }

    public void ClearOrientController() => _orientController = null;

    public bool HasSoftFollowController => _softFollowController != null;

    public void SetSoftFollowController(Unit unit, Vector3? presentationPosition = null)
    {
        if (unit == null || !unit.SimAlive)
        {
            ClearSoftFollowController();
            return;
        }
        bool retarget = !ReferenceEquals(_softFollowController, unit);
        _softFollowController = unit;
        _softFollowPresentation = presentationPosition;
        if (!retarget) return;
        SoftFollowGlideFrom = _smoothedTarget;
        SoftFollowGlideElapsed = 0f;
        Vector3 goal = presentationPosition ?? unit.Position;
        float glideDistance = new Vector2(SoftFollowGlideFrom.X - goal.X,
            SoftFollowGlideFrom.Z - goal.Z).Length();
        SoftFollowGlideDuration = Math.Clamp(glideDistance / 3000f, 0.3f, 0.75f);
        SoftFollowGliding = true;
    }

    public void ClearSoftFollowController()
    {
        _softFollowController = null;
        _softFollowPresentation = null;
        SoftFollowGliding = false;
    }

    public void SetRotationKeys(bool insertDown, bool deleteDown)
    {
        InsertDown = insertDown;
        DeleteDown = deleteDown;
    }

    public void SetPreset(int preset)
    {
        int next = Math.Clamp(preset, 0, Presets.Length - 1);
        if (next == CurrentPreset) return;
        CurrentPreset = next;
        SnapToPreset();
    }

    public void Scroll(float amount)
    {
        if (amount == 0f || !float.IsFinite(amount)) return;
        int next = Math.Clamp(CurrentPreset + Math.Sign(amount), 0, Presets.Length - 1);
        if (next == CurrentPreset) return;
        CurrentPreset = next;
        RestorePresetFields(1f);
    }

    public void Pan(float deltaX, float deltaZ)
    {
        if (_targetController != null || _orientController != null
            || _softFollowController != null) return;
        if (deltaX != 0f || deltaZ != 0f) Panning = false;
        Target += new Vector3(deltaX, 0f, deltaZ);
        ClampTarget();
    }

    public void PanScreen(float deltaX, float deltaY, float viewportHeight)
    {
        if (viewportHeight <= 0f || (deltaX == 0f && deltaY == 0f)) return;
        float worldPerPixel = Presets[CurrentPreset].Distance / viewportHeight;
        var screenRight = new Vector2(MathF.Cos(_horizontalAngle), MathF.Sin(_horizontalAngle));
        var screenUp = new Vector2(-screenRight.Y, screenRight.X);
        Vector2 worldDelta = screenRight * (-deltaX * worldPerPixel)
            + screenUp * (deltaY * worldPerPixel);
        Pan(-worldDelta.X, worldDelta.Y);
    }

    public void SetField(int field, float value, float duration)
    {
        if (field is < 0 or > MaxScriptCameraField || !float.IsFinite(value)) return;
        ReleaseCinematicModel();
        float current = GetField(field);
        _fieldTransitions[field] = new War3CameraFieldTransition
        {
            Start = current,
            Target = value,
            Duration = ScriptDuration(duration),
            Elapsed = 0f,
        };
    }

    public float GetField(int field)
    {
        if (_fieldTransitions.TryGetValue(field, out War3CameraFieldTransition transition))
            return CurrentFieldValue(field, transition);
        Preset preset = Presets[CurrentPreset];
        return field switch
        {
            0 => _distance,
            1 => FarZ,
            2 => RadiansToDegrees(_verticalAngle) + 270f,
            3 => RadiansToDegrees(FieldOfView) * 2f,
            4 => RadiansToDegrees(_rollAngle),
            5 => RadiansToDegrees(_horizontalAngle) + 90f,
            6 => _zOffset,
            7 => NearZ,
            8 => _localPitch,
            9 => RadiansToDegrees(_localYaw),
            _ => 0f,
        };
    }

    public void ResetToGameCamera(float duration)
    {
        ReleaseCinematicModel();
        SetNoise(false, 0f, 0f, false);
        SetNoise(true, 0f, 0f, false);
        ClearTargetController();
        ClearOrientController();
        ClearSoftFollowController();
        RestorePresetFields(duration);
    }

    public void SetNoise(bool target, float magnitude, float velocity, bool verticalOnly)
    {
        ref CameraNoise noise = ref target ? ref _targetNoise : ref _sourceNoise;
        float usable = float.IsFinite(magnitude) ? MathF.Max(0f, magnitude) : 0f;
        noise.Magnitude = usable < NoiseMagnitudeFloor ? 0f : usable;
        noise.Velocity = float.IsFinite(velocity) ? MathF.Max(0f, velocity) : 0f;
        noise.VerticalOnly = verticalOnly;
        noise.Phase = 0f;
        noise.Offset = new Vector3();
    }

    public void SetShake(float magnitude, float duration)
    {
        _shakeMagnitude = MathF.Max(0f, magnitude);
        _shakeDuration = MathF.Max(0.0001f, duration);
        _shakeRemaining = MathF.Max(0f, duration);
        _shakeElapsed = 0f;
    }

    public void Update(float deltaTime, bool up, bool down, bool left, bool right,
        float panSensitivity = 1f)
    {
        if (_modelCamera.Entity != null)
        {
            (Vector3 eye, Vector3 look, float modelFov, float near, float far, float roll) = _modelCamera.Entity.Step(deltaTime);
            Position = eye;
            Target = look;
            _smoothedTarget = look;
            _rollAngle = roll;
            FieldOfView = DegreesToRadians(modelFov) * 0.5f;
            NearZ = MathF.Max(0.1f, near);
            FarZ = MathF.Max(NearZ + 1f, far);
            _distance = Position.DistanceTo(_smoothedTarget);
            UpdatePose();
            return;
        }

        if (_targetController != null && !_targetController.Alive) ClearTargetController();
        if (_orientController != null && !_orientController.Alive) ClearOrientController();
        if (_softFollowController != null && !_softFollowController.Alive)
            ClearSoftFollowController();

        // 方向键/边缘滚屏走玩家设置的「滑动镜头灵敏度」；=1 时与旧行为逐字一致。
        float sensitivity = ClampScale(panSensitivity);
        float velocityZ = (up == down ? 0f : (up ? CameraRates.Forward : -CameraRates.Forward))
            * sensitivity;
        float velocityX = (left == right ? 0f : (right ? CameraRates.Strafe : -CameraRates.Strafe))
            * sensitivity;
        bool scriptedFollow = _targetController != null || _orientController != null;
        if ((velocityX != 0f || velocityZ != 0f) && !scriptedFollow
            && _softFollowController == null)
        {
            Vector2 screenRight = new(-MathF.Cos(_horizontalAngle), MathF.Sin(_horizontalAngle));
            Vector2 screenUp = new(MathF.Sin(_horizontalAngle), MathF.Cos(_horizontalAngle));
            Vector2 world = screenRight * velocityX + screenUp * velocityZ;
            Pan(world.X * deltaTime, world.Y * deltaTime);
        }
        else if (scriptedFollow)
        {
            Unit controlled = _targetController ?? _orientController;
            Vector2 offset = _targetController != null
                ? TargetControllerOffset : OrientControllerOffset;
            Vector3? presentation = _targetController != null
                ? _presentationControllerPosition : null;
            Vector3 sample = presentation ?? controlled.Position;
            Target = new Vector3(sample.X, Target.Y, sample.Z);
            ClampTarget();
            Target += new Vector3(offset.X, 0f, offset.Y);
        }
        else if (Panning)
        {
            _panElapsed = Math.Min(_panDuration, _panElapsed + Math.Max(0f, deltaTime));
            float ratio = _panDuration <= 0f ? 1f : _panElapsed / _panDuration;
            Vector2 value = _panStart.Lerp(_panTarget, ratio);
            Target = new Vector3(value.X, Target.Y, value.Y);
            ClampTarget();
            if (ratio >= 1f) Panning = false;
        }
        else if (_softFollowController != null)
        {
            Vector3 desired = _softFollowPresentation ?? _softFollowController.Position;
            if (SoftFollowGliding)
            {
                SoftFollowGlideElapsed = Math.Min(SoftFollowGlideDuration,
                    SoftFollowGlideElapsed + deltaTime);
                float ratio = SoftFollowGlideDuration <= 0f
                    ? 1f : SoftFollowGlideElapsed / SoftFollowGlideDuration;
                float ease = ratio * ratio * (3f - 2f * ratio);
                Target = new Vector3(
                    SoftFollowGlideFrom.X + (desired.X - SoftFollowGlideFrom.X) * ease,
                    Target.Y,
                    SoftFollowGlideFrom.Z + (desired.Z - SoftFollowGlideFrom.Z) * ease);
                if (ratio >= 1f) SoftFollowGliding = false;
            }
            else
            {
                Target = new Vector3(desired.X, Target.Y, desired.Z);
            }
            ClampTarget();
        }

        Preset preset = Presets[CurrentPreset];
        float presetRotation = InsertDown == DeleteDown
            ? preset.Rotation
            : (InsertDown ? preset.RotationInsert : preset.RotationDelete);
        bool rotationTransition = _fieldTransitions.ContainsKey(5);
        bool aoaTransition = _fieldTransitions.ContainsKey(2);
        bool distanceTransition = _fieldTransitions.ContainsKey(0);
        bool fovTransition = _fieldTransitions.ContainsKey(3);
        float rotation = ResolveField(5, presetRotation, deltaTime);
        _rollAngle = DegreesToRadians(ResolveField(4, 0f, deltaTime));
        float aoa = ResolveField(2, preset.Aoa, deltaTime);
        float distance = MathF.Max(1f, ResolveField(0,
            preset.Distance * ClampedDistanceScale, deltaTime));
        float fov = ResolveField(3, preset.Fov, deltaTime);
        float nearZ = ResolveField(7, preset.NearZ, deltaTime);
        float farZ = ResolveField(1, preset.FarZ, deltaTime);
        _zOffset = ResolveField(6, 0f, deltaTime);
        _localPitch = ResolveField(8, _localPitch, deltaTime);
        _localYaw = DegreesToRadians(ResolveField(9,
            RadiansToDegrees(_localYaw), deltaTime));
        float targetHorizontal = DegreesToRadians(rotation - 90f);
        float targetVertical = DegreesToRadians(aoa - 270f);
        _horizontalAngle = rotationTransition
            ? targetHorizontal
            : ApplyAtRateAngle(_horizontalAngle, targetHorizontal,
                DegreesToRadians(CameraRates.Rotation), deltaTime);
        _verticalAngle = aoaTransition
            ? targetVertical
            : ApplyAtRateAngle(_verticalAngle, targetVertical,
                DegreesToRadians(CameraRates.Aoa), deltaTime);
        _distance = distanceTransition
            ? distance
            : ApplyAtRate(_distance, distance, CameraRates.Distance, deltaTime);
        float targetFov = DegreesToRadians(fov * 0.5f);
        FieldOfView = fovTransition
            ? targetFov
            : ApplyAtRate(FieldOfView, targetFov, DegreesToRadians(CameraRates.Fov), deltaTime);
        NearZ = MathF.Max(0.1f, nearZ);
        FarZ = MathF.Max(NearZ + 1f, farZ);

        if (!scriptedFollow) ClampTarget();
        if (scriptedFollow)
        {
            Unit controlled = _targetController ?? _orientController;
            Vector3 sample = (_targetController != null ? _presentationControllerPosition : null)
                ?? controlled.Position;
            Target = new Vector3(Target.X, sample.Y + _zOffset, Target.Z);
        }
        else UpdateTargetHeight();
        bool presentationReady = (_targetController != null
                && _presentationControllerPosition.HasValue)
            || (_softFollowController != null && _softFollowPresentation.HasValue);
        _smoothedTarget = presentationReady && SmoothingFactor <= 0f
            ? Target
            : SmoothTarget(_smoothedTarget, Target, SmoothingFactor, deltaTime);
        UpdateShake(deltaTime);
        _sourceNoise.Step(deltaTime);
        _targetNoise.Step(deltaTime);
        UpdatePose();
    }

    void SnapToPreset()
    {
        Preset preset = Presets[CurrentPreset];
        _horizontalAngle = DegreesToRadians(preset.Rotation - 90f);
        _verticalAngle = DegreesToRadians(preset.Aoa - 270f);
        _rollAngle = 0f;
        _distance = preset.Distance * ClampedDistanceScale;
        _zOffset = 0f;
        FieldOfView = DegreesToRadians(preset.Fov * 0.5f);
        NearZ = MathF.Max(0.1f, preset.NearZ);
        FarZ = MathF.Max(NearZ + 1f, preset.FarZ);
        _smoothedTarget = Target;
        UpdateTargetHeight();
        UpdatePose();
    }

    void RestorePresetFields(float duration)
    {
        Preset preset = Presets[CurrentPreset];
        ResetField(0, preset.Distance * ClampedDistanceScale, duration);
        ResetField(1, preset.FarZ, duration);
        ResetField(2, preset.Aoa, duration);
        ResetField(3, preset.Fov, duration);
        ResetField(4, 0f, duration);
        ResetField(5, preset.Rotation, duration);
        ResetField(6, 0f, duration);
        ResetField(7, preset.NearZ, duration);
    }

    void ResetField(int field, float target, float duration)
    {
        if (ScriptDuration(duration) <= 0f)
        {
            _fieldTransitions.Remove(field);
            return;
        }
        SetField(field, target, duration);
        War3CameraFieldTransition transition = _fieldTransitions[field];
        transition.RemoveWhenDone = true;
        _fieldTransitions[field] = transition;
    }

    float ResolveField(int field, float fallback, float deltaTime)
    {
        if (!_fieldTransitions.TryGetValue(field, out War3CameraFieldTransition transition))
            return fallback;
        transition.Elapsed = Math.Min(transition.Duration,
            transition.Elapsed + Math.Max(0f, deltaTime));
        float value = CurrentFieldValue(field, transition);
        if (transition.Elapsed >= transition.Duration && transition.RemoveWhenDone)
            _fieldTransitions.Remove(field);
        else
            _fieldTransitions[field] = transition;
        return value;
    }

    static float CurrentFieldValue(int field, War3CameraFieldTransition transition)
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

    void ClampTarget()
    {
        if (Bounds.Z <= Bounds.X || Bounds.W <= Bounds.Y) return;
        Target = new Vector3(
            ClampTargetAxis(Target.X, Bounds.X, Bounds.Z, Margins.X, Margins.Y),
            Target.Y,
            ClampTargetAxis(Target.Z, Bounds.Y, Bounds.W, Margins.W, Margins.Z));
    }

    static float ClampTargetAxis(float value, float min, float max,
        float negativeMargin, float positiveMargin)
        => Math.Clamp(value, min - MathF.Max(0f, negativeMargin),
            max + MathF.Max(0f, positiveMargin));

    void UpdateTargetHeight()
    {
        float ground = _terrainHeight(Target.X, Target.Z);
        if (!float.IsFinite(ground)) return;
        Target = new Vector3(Target.X, ground + Presets[CurrentPreset].Height + _zOffset,
            Target.Z);
    }

    void UpdateShake(float deltaTime)
    {
        if (_shakeRemaining <= 0f)
        {
            ShakeOffset = new Vector3();
            return;
        }
        _shakeRemaining -= Math.Max(0f, deltaTime);
        _shakeElapsed += Math.Max(0f, deltaTime);
        float decay = Math.Clamp(_shakeRemaining / _shakeDuration, 0f, 1f);
        float t = _shakeElapsed;
        ShakeOffset = new Vector3(MathF.Sin(t * 37f), MathF.Sin(t * 41f),
            MathF.Sin(t * 29f)) * (_shakeMagnitude * decay);
        if (_shakeRemaining <= 0f) ShakeOffset = new Vector3();
    }

    void UpdatePose()
    {
        float sinVertical = MathF.Sin(_verticalAngle);
        float horizontal = _horizontalAngle
            + (InheritOrientation && _targetController != null ? _targetController.Facing : 0f);
        var clientOffset = new Vector3(
            _distance * sinVertical * MathF.Sin(horizontal),
            -_distance * sinVertical * MathF.Cos(horizontal),
            _distance * MathF.Cos(_verticalAngle));
        Vector3 offset = ToWorldOffset(clientOffset);
        Vector3 eye = (_orientController != null ? OrientEye : _smoothedTarget + offset)
            + ToWorldOffset(ShakeOffset) + ToWorldOffset(_sourceNoise.Offset);
        float ground = _terrainHeight(eye.X, eye.Z);
        if (_orientController == null && _modelCamera.Entity == null && float.IsFinite(ground)
            && eye.Y < ground + TerrainCollisionClearance)
            eye.Y = ground + TerrainCollisionClearance;
        Position = eye;

        Vector3 look = ViewTarget;
        Vector3 direction = look - Position;
        Vector3 up = direction.X * direction.X + direction.Z * direction.Z < 1e-6f
            ? Vector3.Back : Vector3.Up;
        if (direction.LengthSquared() < 1e-8f) direction = Vector3.Forward;
        Camera.LookAtFromPosition(Position, Position + direction, up);
        if (MathF.Abs(_rollAngle) > 1e-6f)
            Camera.RotateObjectLocal(Vector3.Back, _rollAngle);
        // 世界投影固定竖直 43°；横向由 4:3 逻辑画布给出（War3GameScene.ApplyClassicCanvas），
        // 再横向拉伸到窗口，与客户端经典口径一致。Godot 的 Fov 在 KeepHeight 下是竖直全角。
        Camera.KeepAspect = Camera3D.KeepAspectEnum.Height;
        Camera.Fov = 43f;
        Camera.Near = MathF.Max(0.1f, ProjectionNearZ);
        Camera.Far = MathF.Max(Camera.Near + 1f, ProjectionFarZ);
    }

    static Vector3 ToWorldOffset(Vector3 client)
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

    static float ApplyAtRate(float oldValue, float newValue, float rate, float deltaTime)
    {
        float maxDelta = rate * deltaTime;
        float delta = newValue - oldValue;
        return MathF.Abs(delta) <= maxDelta ? newValue
            : oldValue + MathF.CopySign(maxDelta, delta);
    }

    static float ApplyAtRateAngle(float oldValue, float newValue, float rate, float deltaTime)
    {
        const float twoPi = MathF.PI * 2f;
        float delta = MathF.IEEERemainder(newValue - oldValue, twoPi);
        float maxDelta = rate * deltaTime;
        if (MathF.Abs(delta) <= maxDelta) return newValue;
        return MathF.IEEERemainder(oldValue + MathF.CopySign(maxDelta, delta), twoPi);
    }

    const int MaxScriptCameraField = 9;
    const float ImmediateDurationEpsilon = 0.001f;
    const float NoiseMagnitudeFloor = 2.0000000233721948e-07f;
    const float TerrainCollisionClearance = 32f;
    float _localPitch { get => Cam.LocalPitch; set => Cam.LocalPitch = value; }
    float _localYaw { get => Cam.LocalYaw; set => Cam.LocalYaw = value; }

    static float ScriptDuration(float duration)
    {
        float magnitude = MathF.Abs(duration);
        if (!float.IsFinite(magnitude)) return 0f;
        return magnitude < ImmediateDurationEpsilon ? 0f : magnitude;
    }

    static float DegreesToRadians(float degrees) => degrees * (MathF.PI / 180f);
    static float RadiansToDegrees(float radians) => radians * (180f / MathF.PI);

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

struct CameraNoise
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