
namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    float CameraStateClock { get => State.Settings.CameraStateClock; set => State.Settings.CameraStateClock = value; }

    void HandleServerCameraOp(ET.M2C_War3CameraOp message)
    {
        SceneCameraPort port = State.Visual.CameraPort;
        if (port == null) return;
        switch ((ET.War3CameraOpKind)message.Kind)
        {
            case ET.War3CameraOpKind.Shake:
                port.SetShake(message.X, message.Y);
                break;
            case ET.War3CameraOpKind.Noise:
                port.SetNoise(true, message.X, message.Y, message.Flag);
                break;
            case ET.War3CameraOpKind.TargetFromScript:
                port.SetTargetFromScript(message.X, message.Y);
                break;
            case ET.War3CameraOpKind.QuickPosition:
                port.SetQuickPosition(message.X, message.Y);
                break;
            case ET.War3CameraOpKind.Bounds:
                port.SetBounds(message.X, message.Y, message.Z, message.W);
                break;
            case ET.War3CameraOpKind.Stop:
                port.Stop();
                break;
            case ET.War3CameraOpKind.ResetToGameCamera:
                port.ResetToGameCamera(message.Y);
                break;
            case ET.War3CameraOpKind.PanTo:
                port.PanTo(message.X, message.Y, message.Z);
                break;
            case ET.War3CameraOpKind.SetField:
                port.SetField(message.Field, message.X, message.Y);
                break;
            case ET.War3CameraOpKind.TargetController:
            {
                Unit unit = PresentationById(message.UnitId);
                if (unit != null) port.SetTargetController(unit, message.X, message.Y, message.Flag);
                break;
            }
            case ET.War3CameraOpKind.OrientController:
            {
                Unit unit = PresentationById(message.UnitId);
                if (unit != null) port.SetOrientController(unit, message.X, message.Y);
                break;
            }
            case ET.War3CameraOpKind.CinematicCamera:
                port.SetCinematicCamera(message.Payload);
                break;
            case ET.War3CameraOpKind.Smoothing:
                port.SetSmoothingFactor(message.X);
                break;
        }
    }


    void PushCameraState(float delta)
    {
        SceneCameraPort port = State.Visual.CameraPort;
        ET.War3UnitWorldComponent world = EtUnitWorld;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = world?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (port == null || server == null || sender == null) return;
        CameraStateClock += delta;
        if (CameraStateClock < 0.2f) return;
        CameraStateClock = 0f;
        System.Numerics.Vector3 target = port.Target();
        System.Numerics.Vector3 position = port.Position();
        System.Numerics.Vector4 bounds = port.Bounds();
        System.Numerics.Vector4 margins = port.Margins();
        ET.C2M_War3CameraState message = ET.C2M_War3CameraState.Create();
        message.TargetX = target.X;
        message.TargetY = target.Y;
        message.TargetZ = target.Z;
        message.PositionX = position.X;
        message.PositionY = position.Y;
        message.PositionZ = position.Z;
        message.BoundsX = bounds.X;
        message.BoundsY = bounds.Y;
        message.BoundsZ = bounds.Z;
        message.BoundsW = bounds.W;
        message.MarginsX = margins.X;
        message.MarginsY = margins.Y;
        message.MarginsZ = margins.Z;
        message.MarginsW = margins.W;
        message.ScriptedTargetSet = port.ScriptedTargetTaken();
        message.SmoothingFactor = port.SmoothingFactor();
        message.Fields = new float[10];
        for (int field = 0; field < message.Fields.Length; field++)
            message.Fields[field] = port.GetField(field);
        ET.War3ClientSend.Instance?.Send?.Invoke(sender,
            new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
    }
}
