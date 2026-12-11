using System.Collections.Generic;
using Godot;

namespace ET.WorldEditor.Game;

public partial class War3GameScene
{
    internal void HandleServerWorldEffects(ET.M2C_War3WorldEffects message)
    {
        ET.Scene client = ClientScene.Entity;
        ET.Client.War3VisualWorldComponent component =
            client?.GetComponent<ET.Client.War3VisualWorldComponent>();
        if (component == null && client != null)
            component = client.AddComponent<ET.Client.War3VisualWorldComponent>();
        if (component == null) return;
        long now = (long)Time.GetTicksMsec();
        if (message.Full)
        {
            component.Items.Clear();
            component.AgeBases.Clear();
            component.AgeClocks.Clear();
        }
        foreach (ET.War3WorldEffectInfo info in message.Effects)
        {
            component.Items[info.EffectId] = info;
            component.AgeBases[info.EffectId] = info.Age;
            component.AgeClocks[info.EffectId] = now;
        }
        foreach (long id in message.Removed)
        {
            component.Items.Remove(id);
            component.AgeBases.Remove(id);
            component.AgeClocks.Remove(id);
        }
        component.Effects.Clear();
        component.Effects.AddRange(component.Items.Values);
        component.Revision++;
        AdvanceWorldEffectAges();
    }

    private void AdvanceWorldEffectAges()
    {
        ET.Scene client = ClientScene.Entity;
        ET.Client.War3VisualWorldComponent component =
            client?.GetComponent<ET.Client.War3VisualWorldComponent>();
        if (component == null) return;
        long now = (long)Time.GetTicksMsec();
        List<long> aged = new();
        foreach (KeyValuePair<long, ET.War3WorldEffectInfo> pair in component.Items)
            if (component.AgeBases.ContainsKey(pair.Key) && component.AgeClocks.ContainsKey(pair.Key))
                aged.Add(pair.Key);
        foreach (long key in aged)
        {
            ET.War3WorldEffectInfo info = component.Items[key];
            info.Age = component.AgeBases[key] + (now - component.AgeClocks[key]) / 1000f;
            component.Items[key] = info;
        }
    }

    private void RequestEffectExpire(long effectId)
    {
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = client?.GetComponent<ET.War3UnitWorldComponent>()?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (client == null || server == null || sender == null) return;
        ET.C2M_War3ExpireEffect message = ET.C2M_War3ExpireEffect.Create();
        message.EffectId = effectId;
        ET.War3ClientSend.Instance?.Send?.Invoke(sender,
            new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
    }

    private static float LineMissilePitch(in ET.War3WorldEffectInfo info, float launchZ, float targetZ)
    {
        float dx = info.TargetX - info.LaunchX;
        float dy = info.TargetY - info.LaunchY;
        float distance = Mathf.Max(1f, new Vector2(dx, dy).Length());
        float linearSlope = (targetZ - launchZ) / distance;
        float arcSlope = 4f * info.ArcOffset / distance * (1f - 2f * info.TravelProgress);
        return Mathf.Atan(linearSlope + arcSlope);
    }
}
