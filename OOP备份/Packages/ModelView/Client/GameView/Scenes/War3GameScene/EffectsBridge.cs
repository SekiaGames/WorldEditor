using Godot;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{


    private void QueueEventAbilityArts(ET.War3GameEventInfo info, Unit caster, Unit target, Vector3 point)
    {
        int team = caster?.TeamColorIndex ?? target?.TeamColorIndex ?? 0;

        float life = 3f;
        if (caster != null)
            AddSimArts(info.CasterArts, caster, caster, info.CasterAttachments,
                caster.Position, false, team, life);
        if (target != null && info.TargetArts is { Count: > 0 })
            AddSimArts(info.TargetArts, target, target, info.TargetAttachments,
                target.Position, false, team, life);
        AddSimArts(info.SpecialArts, target ?? caster, target ?? caster, info.SpecialAttachments,
            point, target == null && caster == null, team, life);
        AddSimArts(info.EffectArts, null, target, info.EffectAttachments,
            point, true, team, life);
        AddSimArts(info.AreaEffectArts, null, null, info.EffectAttachments,
            point, true, team, life);
    }

    private void AddSimArts(IReadOnlyList<string> arts, Unit anchor, Unit target,
        IReadOnlyList<string> attachments, Vector3 point, bool worldPosition, int teamColor,
        float life = 3f)
    {
        if (arts == null || arts.Count == 0) return;
        for (int index = 0; index < arts.Count; index++)
        {
            string art = arts[index];
            if (string.IsNullOrWhiteSpace(art)) continue;
            string attachment = attachments != null && index < attachments.Count
                && !string.IsNullOrWhiteSpace(attachments[index])
                ? attachments[index]
                : "origin";
            SimEffectArt simEffect = State.Visual.Presentation.Entity.AddChild<SimEffectArt>();
            simEffect.ModelPath = art;
            simEffect.TargetId = anchor != null ? anchor.SimulationId : 0;
            simEffect.Attachment = attachment;
            simEffect.Position = target != null ? target.Position : point;
            simEffect.WorldPosition = worldPosition || anchor == null;
            simEffect.TeamColor = teamColor;
            simEffect.Life = life;
            State.Visual.Presentation.Entity.SimEffectArts.Add(simEffect);
        }
    }

    private void CollectSimEffectArts(float delta)
    {
        for (int index = State.Visual.Presentation.Entity.SimEffectArts.Count - 1; index >= 0; index--)
        {
            EntityRef<SimEffectArt> reference = State.Visual.Presentation.Entity.SimEffectArts[index];
            SimEffectArt art = reference.Entity;
            if (art == null)
            {
                State.Visual.Presentation.Entity.SimEffectArts.RemoveAt(index);
                continue;
            }
            art.Age += delta;
            if (art.Age >= art.Life)
            {
                State.Visual.Presentation.Entity.SimEffectArts.RemoveAt(index);
                art.Dispose();
                continue;
            }
            Unit anchor = art.TargetId != 0 ? PresentationById(art.TargetId) : null;
            DrawVisualEffect(delta, new VisualEffectRequest(
                new VisualEffectKey(2, art, 0, 0), art.ModelPath, anchor, art.Attachment,
                art.Position, art.WorldPosition, art.Scale, art.Age, false,
                System.Numerics.Vector4.One, art.TeamColor, false, null, null, 0L));
        }
    }
}
