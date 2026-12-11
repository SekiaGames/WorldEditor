using System.Collections.Generic;
using Godot;
using ET.Client;

namespace ET.WorldEditor.Game;

public partial class War3GameScene
{
    internal int PlaybackCount => ClientScene.Entity?.GetComponent<ET.Client.War3UnitPathComponent>()?.Active.Count ?? 0;

    private void AdvanceUnitPaths()
    {
        ET.Client.War3UnitPathComponent paths = ClientScene.Entity?.GetComponent<ET.Client.War3UnitPathComponent>();
        if (paths == null) return;
        long now = (long)Time.GetTicksMsec();
        float dt = paths.LastTicks == 0 ? 0f : Mathf.Min((now - paths.LastTicks) / 1000f, 0.2f);
        paths.LastTicks = now;
        if (dt <= 0f) return;
        List<int> done = null;
        foreach (KeyValuePair<int, EntityRef<War3UnitPathPlayback>> pair in paths.Active)
        {
            War3UnitPathPlayback playback = pair.Value.Entity;
            Unit unit = playback == null ? null : PresentationById(pair.Key);
            if (unit == null || !unit.Alive) { (done ??= new List<int>()).Add(pair.Key); continue; }
            bool caughtUp = playback.Tick(now, 120);
            unit.Position = new Vector3(playback.X, unit.Position.Y, playback.Z);
            if (playback.Waiting && caughtUp) (done ??= new List<int>()).Add(pair.Key);
        }
        if (done == null) return;
        foreach (int id in done)
        {
            if (!paths.Active.TryGetValue(id, out EntityRef<War3UnitPathPlayback> playback)) continue;
            paths.Active.Remove(id);
            playback.Entity?.Dispose();
        }
    }
}
