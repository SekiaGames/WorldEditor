namespace ET.OpenWC3.Game;


[EnableClass]
public sealed partial class JassGameNatives
{
    public bool CanPlayerControl(int playerId, UnitLegacy unit, bool advanced = false) =>
        World.CanControl(unit, playerId, advanced);

    public bool PlayerAlliance(int sourceId, int targetId, int type)
    {
        PlayerState source = Player(sourceId);
        if (source.Alliances.TryGetValue((targetId, type), out bool value)) return value;
        if (sourceId == targetId) return type is >= 0 and <= 7;
        return type == 0 && (sourceId == 15 || targetId == 15);
    }

    public bool PlayerAllied(int playerId, int otherPlayerId) =>
        PlayerAlliance(playerId, otherPlayerId, 0);

    internal bool PlayersStrictlyHostile(int playerId, int otherPlayerId) =>
        !PlayerAllied(playerId, otherPlayerId);

    public bool GetPlayerAlliance(int sourceId, int targetId, int type) =>
        PlayerAlliance(sourceId, targetId, type);

    public void SetAllianceState(int sourceId, int targetId, int type, bool enabled)
    {
        Player(sourceId).Alliances[(targetId, type)] = enabled;
        if (type is 5 or 9)
            foreach (UnitLegacy unit in World.Units) RefreshSharedVision(unit, targetId);
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.PlayerAllianceChanged,
            TriggerPlayerId = sourceId,
            AllianceTypeId = type,
        });
    }

    public void RefreshAllianceVision(UnitLegacy unit)
    {
        for (int recipient = 0; recipient < 16; recipient++)
            RefreshSharedVision(unit, recipient);
    }

    void RefreshSharedVision(UnitLegacy unit, int recipient)
    {
        if (unit == null || recipient is < 0 or > 15) return;
        ushort bit = (ushort)(1 << recipient);
        if (PlayerAlliance(unit.PlayerId, recipient, 5)
            || PlayerAlliance(unit.PlayerId, recipient, 9))
            unit.AllianceVisionMask |= bit;
        else
            unit.AllianceVisionMask &= (ushort)~bit;
    }

    public bool IsPlayerEnemy(int playerId, int otherPlayerId) =>
        !PlayerAllied(playerId, otherPlayerId);

    public bool ArePlayersHostile(int playerId, int otherPlayerId) =>
        PlayersStrictlyHostile(playerId, otherPlayerId);
}