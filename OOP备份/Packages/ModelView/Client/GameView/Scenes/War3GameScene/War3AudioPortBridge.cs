using System.Collections.Generic;

namespace ET.WorldEditor.Game
{
    public partial class War3GameScene
    {
        float AudioStateClock { get => State.Settings.AudioStateClock; set => State.Settings.AudioStateClock = value; }

        internal void HandleServerAudioOp(M2C_War3AudioOp message)
        {
            AudioPortBridge port = State.Visual.AudioPort;
            if (port == null) return;
            War3AudioOpKind kind = (War3AudioOpKind)message.Kind;
            switch (kind)
            {
                case War3AudioOpKind.Start:
                    port.Start(message.Payload,
                        new System.Numerics.Vector3(message.X, message.Y, message.Z),
                        message.Looping, message.Positional, message.Volume, message.Pitch,
                        message.MinDistance, message.MaxDistance, message.Channel,
                        message.CutoffDistance);
                    break;
                case War3AudioOpKind.Stop:
                    port.Stop(message.Handle);
                    break;
                case War3AudioOpKind.FadeOut:
                    if (message.Rate > 0) port.FadeOutByRate(message.Handle, message.Rate);
                    else port.FadeOut(message.Handle, message.Volume);
                    break;
                case War3AudioOpKind.FadeIn:
                    port.FadeIn(message.Handle, message.Rate);
                    break;
                case War3AudioOpKind.SetVolume:
                    port.SetVolume(message.Handle, message.Volume);
                    break;
                case War3AudioOpKind.SetPitch:
                    port.SetPitch(message.Handle, message.Pitch);
                    break;
                case War3AudioOpKind.SetPosition:
                    port.SetPosition(message.Handle,
                        new System.Numerics.Vector3(message.X, message.Y, message.Z));
                    break;
                case War3AudioOpKind.Seek:
                    if (message.Flag) port.SeekThematicMusic(message.Milliseconds);
                    else if (message.Handle == 0) port.SeekMusic(message.Milliseconds);
                    else port.Seek(message.Handle, message.Milliseconds);
                    break;
                case War3AudioOpKind.Music:
                    port.PlayMusic(message.Payload, message.Milliseconds);
                    break;
                case War3AudioOpKind.MusicEx:
                    port.PlayMusicEx(message.Payload, (int)message.X, message.Milliseconds);
                    break;
                case War3AudioOpKind.MapMusic:
                    port.SetMapMusic(message.Payload, message.Flag, message.Milliseconds);
                    break;
                case War3AudioOpKind.StopMusic:
                    port.StopMusic(message.Flag);
                    break;
                case War3AudioOpKind.ResumeMusic:
                    port.ResumeMusic();
                    break;
                case War3AudioOpKind.MusicVolume:
                    port.SetMusicVolume(message.Volume);
                    break;
                case War3AudioOpKind.ThematicMusic:
                    port.PlayThematicMusic(message.Payload, message.Milliseconds);
                    break;
                case War3AudioOpKind.ThematicMusicEx:
                    port.PlayThematicMusicEx(message.Payload, (int)message.X);
                    break;
                case War3AudioOpKind.EndThematicMusic:
                    port.EndThematicMusic(message.Flag);
                    break;
                case War3AudioOpKind.ChannelVolume:
                    port.SetChannelVolume(message.Channel, message.Volume, message.Z);
                    break;
                case War3AudioOpKind.StackedRegister:
                    port.RegisterStackedSound(message.Payload, message.X, message.Y);
                    break;
                case War3AudioOpKind.StackedClear:
                    port.ClearStackedSound(message.Payload, message.X, message.Y);
                    break;
                case War3AudioOpKind.StackedRectSet:
                    port.SetStackedSoundRect(message.Payload, message.X, message.Y, message.Z,
                        message.W);
                    break;
                case War3AudioOpKind.StackedRectClear:
                    port.ClearStackedSoundRect(message.Payload);
                    break;
                case War3AudioOpKind.StackedRectRegister:
                    port.RegisterStackedSoundRect(message.Payload, message.X, message.Y,
                        message.Z, message.W, message.Flag);
                    break;
                case War3AudioOpKind.StackedRectUnregister:
                    port.UnregisterStackedSoundRect(message.Payload, message.X, message.Y,
                        message.Z, message.W, message.Flag);
                    break;
                case War3AudioOpKind.Cone:
                    port.SetSoundCone(message.Handle, message.X, message.Y, message.Z);
                    break;
                case War3AudioOpKind.ConeOrientation:
                    port.SetSoundConeOrientation(message.Handle, message.X, message.Y, message.Z);
                    break;
                case War3AudioOpKind.Velocity:
                    port.SetSoundVelocity(message.Handle, message.X, message.Y, message.Z);
                    break;
                case War3AudioOpKind.Preload:
                    port.PreloadSound(message.Payload, message.Bytes);
                    break;
            }
        }

        void PushAudioState(float delta)
        {
            AudioPortBridge port = State.Visual.AudioPort;
            ET.War3UnitWorldComponent world = EtUnitWorld;
            ET.Scene client = ClientScene.Entity;
            ET.Scene server = world?.ServerScene.Entity;
            ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
            if (port == null || server == null || sender == null) return;
            AudioStateClock += delta;
            if (AudioStateClock < 0.5f) return;
            AudioStateClock = 0f;
            List<uint> handles = new();
            List<bool> playing = new();
            List<float> durations = new();
            port.CollectStates(handles, playing, durations);
            if (handles.Count == 0) return;
            C2M_War3AudioState message = C2M_War3AudioState.Create();
            message.Handles = handles;
            message.Playing = playing;
            message.Durations = durations;
            ET.War3ClientSend.Instance?.Send?.Invoke(sender, new FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        }
    }
}
