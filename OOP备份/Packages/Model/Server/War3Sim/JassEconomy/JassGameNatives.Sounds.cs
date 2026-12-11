using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{

    static SoundFadeParams ReadFade(SoundRef sound, int fadeIn, int fadeOut,
        bool stopWhenOutOfRange, bool eaxSetting, JassGameNatives owner)
    {
        var parameters = new SoundFadeParams
        {
            FadeInRate = (uint)fadeIn == 0 ? 1 : fadeIn,
            FadeOutRate = (uint)fadeOut == 0 ? 1 : fadeOut,
            StopWhenOutOfRange = stopWhenOutOfRange,
        };
        sound.EaxSetting = eaxSetting;
        War3SoundOps.SetFade(owner.World, sound, parameters);
        return parameters;
    }

    public SoundRef CreateSound(string resource, bool looping, bool is3D,
        bool stopWhenOutOfRange = false, int fadeIn = 1, int fadeOut = 1,
        string eaxSetting = null)
    {
        SoundRef sound = War3SoundOps.Create(World);
        sound.Resource = resource ?? "";
        sound.Looping = looping;
        sound.Is3D = is3D;
        ReadFade(sound, fadeIn, fadeOut, stopWhenOutOfRange,
            !string.IsNullOrEmpty(eaxSetting), this);
        return sound;
    }

    public SoundRef CreateSoundFromLabel(string label, bool looping, bool is3D,
        bool stopWhenOutOfRange = false, int fadeIn = 1, int fadeOut = 1,
        string eaxSetting = null)
    {
        string resource = AudioScene.ResolveWar3SoundLabel(label) ?? label;
        SoundRef sound = War3SoundOps.Create(World);
        sound.Resource = resource ?? "";
        sound.Looping = looping;
        sound.Is3D = is3D;
        if (AudioScene.TryGetWar3SoundParams(label, out SoundLabelParams soundParams) == true
            && soundParams.Channel is int channel)
            sound.Channel = AudioScene.ResolveWar3SoundChannel(channel);
        ReadFade(sound, fadeIn, fadeOut, stopWhenOutOfRange,
            !string.IsNullOrEmpty(eaxSetting), this);
        return sound;
    }

    public SoundRef CreateMIDISound(string label, int fadeIn = 1, int fadeOut = 1)
    {
        SoundLabelParams midiParams = default;
        string resolved = AudioScene.ResolveWar3MidiLabel(label, out midiParams);
        SoundRef sound = War3SoundOps.Create(World);
        sound.Resource = resolved ?? label ?? "";
        sound.Looping = midiParams.Looping;
        sound.Volume = Math.Clamp(midiParams.Volume, 0, 127);
        sound.Pitch = MathF.Max(.01f, midiParams.Pitch);
        ReadFade(sound, fadeIn, fadeOut, false, false, this);
        return sound;
    }

    public SoundRef CreateSoundFilenameWithLabel(string fileName, bool looping, bool is3D,
        bool stopWhenOutOfRange, int fadeIn, int fadeOut, string entryName)
    {
        SoundRef sound = War3SoundOps.Create(World);
        sound.Resource = fileName ?? "";
        sound.Looping = looping;
        sound.Is3D = is3D;
        ApplySoundLabelParams(sound, entryName);
        ReadFade(sound, fadeIn, fadeOut, stopWhenOutOfRange, false, this);
        return sound;
    }

    public void ApplySoundLabelParams(SoundRef sound, string label)
    {
        if (sound == null || AudioScene.TryGetWar3SoundParams(label, out SoundLabelParams p) != true)
            return;
        if (!string.IsNullOrEmpty(p.Resource)) sound.Resource = p.Resource;
        sound.Volume = Math.Clamp(p.Volume, 0, 127);
        sound.Pitch = MathF.Max(.01f, p.Pitch);
        sound.MinDistance = p.MinDistance;
        sound.MaxDistance = p.MaxDistance;
        sound.DistanceCutoff = p.DistanceCutoff;
        sound.Looping = p.Looping;
        if (p.Channel is int channel) sound.Channel = AudioScene.ResolveWar3SoundChannel(channel);
    }

    public void StartSound(SoundRef sound)
    {
        if (sound == null) return;
        if (sound.Source != 0) AudioScene.StopWar3Sound(sound.Source);
        if (sound.AttachedUnit != null)
            sound.Position = new System.Numerics.Vector3(
                sound.AttachedUnit.Pos.X, sound.AttachedUnit.Pos.Y, 0);
        sound.Source = AudioScene.StartWar3Sound(sound.Resource, sound.Position, sound.Looping,
            sound.Is3D, sound.Volume / 127f, sound.Pitch, sound.MinDistance,
            sound.MaxDistance, sound.Channel, sound.DistanceCutoff);
        if (sound.Duration <= 0)
            sound.Duration = Math.Max(0,
                (int)Math.Round(AudioScene.War3SoundDuration(sound.Resource) * 1000));
        sound.PlaybackSeconds = 0;
        sound.Started = true;
        sound.Playing = sound.Source != 0 || sound.Duration > 0 || sound.Looping;
    }

    public void StopSound(SoundRef sound, bool killWhenDone = false, bool fadeOut = false)
    {
        if (sound == null) return;
        if (fadeOut && sound.Source != 0)
        {
            AudioScene.FadeOutWar3SoundByRate(sound.Source,
                War3SoundOps.TryGetFade(World, sound, out SoundFadeParams fade) ? fade.FadeOutRate : 1);
            sound.Playing = sound.Source != 0 || sound.Looping;
        }
        else
        {
            if (sound.Source != 0) AudioScene.StopWar3Sound(sound.Source);
            sound.Source = 0;
            sound.Playing = false;
        }
        if (killWhenDone) sound.KillWhenDone = true;
        if (sound.KillWhenDone && !sound.Looping && !sound.Playing)
            War3SoundOps.Destroy(World, sound);
    }

    public void KillSoundWhenDone(SoundRef sound)
    {
        if (sound != null) sound.KillWhenDone = true;
    }

    public void DestroySound(SoundRef sound)
    {
        if (sound == null) return;
        if (sound.Source != 0) AudioScene.StopWar3Sound(sound.Source);
        sound.Source = 0;
        sound.Playing = false;
        War3SoundOps.Destroy(World, sound);
    }

    public void SetSoundVolume(SoundRef sound, float volume)
    {
        if (sound == null) return;
        sound.Volume = Math.Clamp(volume, 0, 127);
        if (sound.Source != 0) AudioScene.SetWar3SoundVolume(sound.Source, sound.Volume / 127f);
    }

    public void SetSoundPitch(SoundRef sound, float pitch)
    {
        if (sound == null) return;
        sound.Pitch = MathF.Max(.01f, pitch);
        if (sound.Source != 0) AudioScene.SetWar3SoundPitch(sound.Source, sound.Pitch);
    }

    public void SetSoundPosition(SoundRef sound, float x, float y)
    {
        if (sound == null) return;
        sound.Position = new System.Numerics.Vector3(x, y, 0);
        if (sound.Source != 0) AudioScene.SetWar3SoundPosition(sound.Source, sound.Position);
    }

    public void AttachSoundToUnit(SoundRef sound, UnitLegacy unit)
    {
        if (sound == null) return;
        sound.AttachedUnit = unit;
        if (unit != null)
            sound.Position = new System.Numerics.Vector3(unit.Pos.X, unit.Pos.Y, 0);
    }

    public void SetSoundDistanceCutoff(SoundRef sound, float cutoff)
    {
        if (sound != null) sound.DistanceCutoff = Math.Max(0, cutoff);
    }

    public void SetSoundDistances(SoundRef sound, float minDistance, float maxDistance)
    {
        if (sound == null) return;
        sound.MinDistance = Math.Max(0, minDistance);
        sound.MaxDistance = Math.Max(sound.MinDistance, maxDistance);
    }

    public void SetSoundDuration(SoundRef sound, int duration)
    {
        if (sound != null) sound.Duration = Math.Max(0, duration);
    }

    public int GetSoundDuration(SoundRef sound)
    {
        if (sound != null && sound.Duration <= 0)
            sound.Duration = Math.Max(0,
                (int)Math.Round(AudioScene.War3SoundDuration(sound.Resource) * 1000));
        return sound?.Duration ?? 0;
    }

    public int GetSoundFileDuration(string resource) => Math.Max(0,
        (int)Math.Round(AudioScene.War3SoundDuration(resource) * 1000));

    public bool TriggerWaitForSound(SoundRef sound, float offset) => false;

    public void PlayMusic(string name, int fadeInMs = 0) => AudioScene.PlayWar3Music(name, fadeInMs);

    public void PlayMusicEx(string name, int fromMs, int fadeInMs) =>
        AudioScene.PlayWar3MusicEx(name, fromMs, fadeInMs);

    public void StopMusic(bool fade = true) => AudioScene.StopWar3Music(fade);

    public void ResumeMusic() => AudioScene.ResumeWar3Music();

    public void SetMapMusic(string list, bool random, int index = -1) =>
        AudioScene.SetWar3MapMusic(list, random, index);

    public void ClearMapMusic() => AudioScene.StopWar3Music(false);

    public void SetMusicVolume(float volume) => AudioScene.SetWar3MusicVolume(volume);

    public void PlayThematicMusic(string name, int fadeInMs = 0) =>
        AudioScene.PlayWar3ThematicMusic(name, fadeInMs);

    public void PlayThematicMusicEx(string name, int fromMs) =>
        AudioScene.PlayWar3ThematicMusicEx(name, fromMs);

    public void EndThematicMusic(bool fade = true) => AudioScene.EndWar3ThematicMusic(fade);

    public void SetStackedSound(string label, float x, float y) =>
        AudioScene.RegisterWar3StackedSound(label, x, y);

    public void ClearStackedSound(string label, float x, float y) =>
        AudioScene.ClearWar3StackedSound(label, x, y);

    public void RegisterStackedSound(SoundRef sound, bool byPosition,
        float rectWidth, float rectHeight)
    {
        if (sound == null) return;
        AudioScene.RegisterWar3StackedSoundRect(sound.Resource, sound.Position.X, sound.Position.Y,
            rectWidth, rectHeight, byPosition);
    }

    public void UnregisterStackedSound(SoundRef sound, bool byPosition,
        float rectWidth, float rectHeight)
    {
        if (sound == null) return;
        AudioScene.UnregisterWar3StackedSoundRect(sound.Resource, sound.Position.X, sound.Position.Y,
            rectWidth, rectHeight, byPosition);
    }

    public void SetSoundParamsFromLabel(SoundRef sound, string label) =>
        ApplySoundLabelParams(sound, label);

    public void SetSoundChannel(SoundRef sound, int channel)
    {
        if (sound == null) return;
        sound.Channel = AudioScene.ResolveWar3SoundChannel(channel);
    }

    public void SetSoundConeAngles(SoundRef sound, float inside, float outside,
        int outsideVolume)
    {
        if (sound == null) return;
        AudioScene.SetWar3SoundCone(sound.Source, inside, outside, outsideVolume);
    }

    public void SetSoundConeOrientation(SoundRef sound, float x, float y, float z)
    {
        if (sound == null) return;
        AudioScene.SetWar3SoundConeOrientation(sound.Source, x, y, z);
    }

    public void SetSoundVelocity(SoundRef sound, float x, float y, float z)
    {
        if (sound == null) return;
        AudioScene.SetWar3SoundVelocity(sound.Source, x, y, z);
    }

    public bool GetSoundIsPlaying(SoundRef sound) => sound != null && sound.Playing
        && (sound.Source == 0 || AudioScene.IsWar3SoundPlaying(sound.Source) != false);

    public bool GetSoundIsLoading(SoundRef sound) =>
        false;

    public bool SetSoundPlayPosition(SoundRef sound, int millisecs) =>
        sound?.Source is > 0 && AudioScene.SeekWar3Sound(sound.Source, millisecs) == true;

    public bool SetMusicPlayPosition(int millisecs) => AudioScene.SeekWar3Music(millisecs) == true;

    public bool SetThematicMusicPlayPosition(int millisecs) =>
        AudioScene.SeekWar3ThematicMusic(millisecs) == true;
}