using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    void StepSoundPlayback(float deltaTime)
    {
        List<SoundRef> sounds = War3SoundOps.All(World);
        for (int index = sounds.Count - 1; index >= 0; index--)
        {
            SoundRef sound = sounds[index];
            if (sound.Playing && deltaTime > 0)
            {
                sound.PlaybackSeconds += deltaTime * Math.Max(.01f, sound.Pitch);
                if (!sound.Looping && sound.Duration > 0
                    && sound.PlaybackSeconds >= sound.Duration / 1000f)
                {
                    if (sound.Source != 0) AudioScene.StopWar3Sound(sound.Source);
                    sound.Source = 0;
                    sound.Playing = false;
                }
            }
            if (!sound.Looping && sound.KillWhenDone && sound.Started
                && !sound.Playing && sound.Source == 0)
                War3SoundOps.Destroy(World, sound);
            else if (sound.AttachedUnit != null && sound.Source != 0)
            {
                sound.Position = new System.Numerics.Vector3(
                    sound.AttachedUnit.Pos.X, sound.AttachedUnit.Pos.Y, 0);
                AudioScene.SetWar3SoundPosition(sound.Source, sound.Position);
            }
        }
    }
}