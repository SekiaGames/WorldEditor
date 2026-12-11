
using Godot;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private int _simCastLogBudget = 24;

    internal void PlaySimOrderAck(bool attack)
    {
        Unit unit = PrimarySelection();
        if (unit == null) return;
        float duration = State.Visual.Audio.Entity.AckSounds.Entity?.PlayOrderAck(unit, attack) ?? 0f;
        State.Visual.World.Entity.NewHud?.PlayPortraitTalk(unit, duration);
    }

    private void OnServerSpellCast(ET.War3GameEventInfo info)
    {
        Unit caster = PresentationById(info.UnitId);
        if (caster == null) return;
        string id = info.AbilityRawcode ?? "";
        if (string.IsNullOrEmpty(id)) return;
        State.Visual.Audio.Entity.AckSounds.Entity?.PlaySpellCast(caster, id, caster.Position + new Vector3(0f, 80f, 0f));

        if (_simCastLogBudget <= 0) return;
        _simCastLogBudget--;
        Unit target = PresentationById(info.SourceId);
        string victim = target != null ? $" → {target.Type?.Name}（{target.Hp:0}/{target.MaxHp:0}）" : "";
        Log.Info($"[SIM-CAST] {caster.Type?.Name}(P{caster.Player}) 施放 {info.AbilityName ?? id}{victim}");
    }

    private void OnServerUnitDamaged(ET.War3GameEventInfo info)
    {
        if (!info.IsAttack) return;
        Unit attacker = PresentationById(info.SourceId);
        Unit target = PresentationById(info.UnitId);
        if (attacker == null || target == null) return;
        OnAttackLanded(attacker, target);
        if (State.Settings.ShowDamageNumbers && info.Amount > 0f
            && (ET.OpenWC3.DamageType)info.DamageType != ET.OpenWC3.DamageType.Magic)
            State.Visual.FloatingTexts.Entity?.ShowOrdinaryDamage(target, info.Amount);
    }

    private void OnServerUnitAttacked(ET.War3GameEventInfo info)
    {
        Unit victim = PresentationById(info.UnitId);
        Unit attacker = PresentationById(info.SourceId);
        if (attacker == null || victim == null) return;
        OnUnitAttacked(attacker, victim);
        attacker.View?.PlayAttack(1f);
        if (!string.IsNullOrWhiteSpace(attacker.Type?.MissileScene))
            OnMissileFired(attacker, victim);
    }

    private void OnServerSpellEffect(ET.War3GameEventInfo info)
    {
        Unit caster = PresentationById(info.UnitId);
        Unit target = PresentationById(info.SourceId);
        if (caster == null) return;

        Vector3 point = ToWorld(info.PointX, info.PointY);
        if (State.Visual.World.Entity.Map.Entity?.Terrain.Corners != null)
            point.Y = MapWorldBuilder.HeightAt(State.Visual.World.Entity.Map.Entity.Terrain, point.X, point.Z);
        QueueEventAbilityArts(info, caster, target, point);
        if (target != null && !string.IsNullOrWhiteSpace(info.MissileArt))
            OnAbilityMissileFired(caster, info.AbilityName, info.AbilityRawcode, info.MissileArt,
                info.MissileArc, info.MissileSpeed, target);
    }

    private void OnServerUnitRevived(ET.War3GameEventInfo info)
    {
        Unit hero = PresentationById(info.UnitId);
        if (hero == null) return;
        OnHeroRevived(hero);
    }
}
