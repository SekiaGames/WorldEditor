using ET.WorldEditor.Game.UI;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private void OnUnitDied(Unit unit)
    {
        if (unit != null && unit.IsHero)
        {
            AddChatLine($"{PlayerName(unit.Player)} 的 {unit.Type?.Name} 阵亡");
        }

        DropFromSelection(unit);
        RefreshHud();

        string deathSound = HeroPresentation.DeathSound(unit, State.Sim.ViewPlayer, AreAllied);
        if (deathSound != null) PlayUiSound(deathSound);

        if (unit is { IsBuilding: true, IsIllusion: false, View: { FogFrozen: true, FogSeen: true } })
            RememberFallenBuilding(unit);
    }

    private void OnUnitAttacked(Unit attacker, Unit victim)
    {
        if (victim == null || victim.Player != State.Sim.ViewPlayer) return;
        PlayUiSound(AttackSoundOf(victim));
    }

    private static string AttackSoundOf(Unit victim)
        => victim.IsBuilding ? "TownAttackSound" : "UnderAttackSound";

    private void RememberFallenBuilding(Unit unit)
    {
        unit.View.FogMemorial = true;
        State.EnsureScouting().Observe(unit.SimulationId, unit.Position.X, unit.Position.Z, unit.View);
        Log.Info($"[FOG] {unit.Type?.Id} 在雾中被拆，保留最后看到的模型");
    }

}
