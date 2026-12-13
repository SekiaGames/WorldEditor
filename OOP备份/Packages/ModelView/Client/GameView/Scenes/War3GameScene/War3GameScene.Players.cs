using ET;
using Random = System.Random;
using MeleeRules = ET.OpenWC3.Game.MeleeRules;
using MapPlayerInfo = ET.OpenWC3.MapBrowser.MapPlayerInfo;
using MapForceInfo = ET.OpenWC3.MapBrowser.MapForceInfo;
using System;
using System.Collections.Generic;
using ET.Client;
using ET.WorldEditor.Game.UI;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{


    private PlayerSlot Slot(int id)
    {
        if (id < 0 || id >= State.PlayerSlots.Length) return null;
        ref ET.EntityRef<PlayerSlot> slotRef = ref State.PlayerSlots[id];
        if (slotRef.Entity == null) slotRef = State.AddChild<PlayerSlot, int>(id);
        return slotRef.Entity;
    }

    private ET.War3PlayerStateComponent EtPlayer(int player) =>
        player >= 0
            ? ClientScene.Entity?.GetComponent<ET.War3PlayerComponent>()
                ?.GetChild<ET.War3Player>(player)?.GetComponent<ET.War3PlayerStateComponent>()
            : null;

    private int GoldOf(int player) => EtPlayer(player)?.Gold ?? 0;

    private int LumberOf(int player) => EtPlayer(player)?.Lumber ?? 0;

    private int FoodUsedOf(int player) => EtPlayer(player)?.FoodUsed ?? 0;

    private int FoodCapOf(int player) => EtPlayer(player)?.FoodCap ?? 0;

    internal int PlayerTechLevel(int player, string upgradeId) => PlayerTechLevel(player, TechIdOf(upgradeId));

    internal int PlayerTechLevel(int player, int techId)
    {
        long key = ((long)player << 32) | (uint)techId;
        ET.Client.War3ClientPlayerTechComponent tech =
            ClientScene.Entity?.GetComponent<ET.Client.War3ClientPlayerTechComponent>();
        return tech != null && tech.Levels.TryGetValue(key, out int level) ? level : 0;
    }

    private static int TechIdOf(string upgradeId)
    {
        int value = 0;
        for (int index = 0; index < 4; index++)
            value = (value << 8) | (index < (upgradeId?.Length ?? 0) ? upgradeId[index] : ' ');
        return value;
    }

    private bool DisplayPlayerAlliance(int source, int target, int type)
    {
        ET.War3PlayerStateComponent mirror = EtPlayer(source);
        if (mirror == null) return PlayerAlliance(source, target, type);
        int mask = type switch
        {
            0 => mirror.AllyMask,
            5 => mirror.VisionMask,
            6 => mirror.ControlMask,
            _ => 0,
        };
        return target is >= 0 and < 32 && (mask & (1 << target)) != 0;
    }

    private IEnumerable<PlayerSlot> Slots()
    {
        foreach (int id in State.Sim.Active)
        {
            PlayerSlot slot = Slot(id);
            if (slot != null) yield return slot;
        }
    }

    private void ResolveStartingPlayerRaces()
    {
        if (State.Visual.World.Entity.Map.Entity == null) return;
        int seed = System.Environment.TickCount;
        var random = new Random(seed);
        bool localChoice = State.Sim.SelectedRace is >= 1 and <= 4;
        bool rerollRandomSeats = localChoice && State.Visual.World.Entity.Map.Entity.Info?.HasFixedPlayerSettings != true;
        int changed = 0;
        for (int index = 0; index < State.Visual.World.Entity.Map.Entity.Players.Count; index++)
        {
            MapPlayerInfo player = State.Visual.World.Entity.Map.Entity.Players[index];
            if (!MeleeRules.IsPlayingController(player.Controller)) continue;
            if (!MeleeRules.TryResolveStartingRace(player.Race, player.Id == State.Sim.ViewPlayer, localChoice,
                State.Sim.SelectedRace, State.Sim.ForcedAiRace, rerollRandomSeats, random, out int race)) continue;

            int previous = player.Race;
            player.Race = race;
            changed++;
            Log.Info($"[INIT] P{player.Id} 种族 {RaceName(previous)}→{RaceName(race)}"
                + $"（{RaceSource(player, localChoice, rerollRandomSeats, seed)}）");
        }
        if (changed > 0)
            Log.Info($"[INIT] 种族落定 {changed} 个座位 seed={seed}"
                + $"，固定玩家设置={State.Visual.World.Entity.Map.Entity.Info?.HasFixedPlayerSettings == true}");
    }

    private string RaceSource(MapPlayerInfo player, bool localChoice, bool rerollRandomSeats, int seed)
    {
        if (player.Id == State.Sim.ViewPlayer && localChoice) return "玩家所选";
        if (State.Sim.ForcedAiRace is >= 1 and <= 4) return "--ai-race";
        return rerollRandomSeats ? $"按本地所选重掷 seed={seed}" : $"种子随机 seed={seed}";
    }

    private void ResolveActivePlayers()
    {
        State.Sim.Active.Clear();
        State.Sim.PlayerNames.Clear();

        var seats = new List<MapPlayerInfo>();
        foreach (MapPlayerInfo player in State.Visual.World.Entity.Map.Entity.Players)
        {
            if (!MeleeRules.IsPlayingController(player.Controller)) continue;
            if (player.StartX == 0f && player.StartY == 0f) continue;
            seats.Add(player);
            State.Sim.PlayerNames[player.Id] = War3Strings.Resolve(player.Name);
        }

        if (seats.Count == 0)
        {
            Log.Info("[INIT] w3i 没有可玩座位，退回 P0");
            State.Sim.Active.Add(0);
            State.Sim.ViewPlayer = 0;
            return;
        }

        if (State.Sim.ActiveSlots.Count > 0)
        {
            foreach (MapPlayerInfo player in seats)
            {
                if (State.Sim.ActiveSlots.Contains(player.Id)) State.Sim.Active.Add(player.Id);
            }
        }
        else if (State.Sim.ActivePlayers > 0)
        {
            for (int i = 0; i < seats.Count && i < State.Sim.ActivePlayers; i++) State.Sim.Active.Add(seats[i].Id);
        }
        else
        {
            foreach (MapPlayerInfo player in seats) State.Sim.Active.Add(player.Id);
        }

        if (State.Sim.Active.Count == 0) State.Sim.Active.Add(seats[0].Id);
        if (!State.Sim.Active.Contains(State.Sim.ViewPlayer)) State.Sim.ViewPlayer = seats[0].Id;

        BuildAlliances();

        var active = new List<int>(State.Sim.Active);
        active.Sort();
        Log.Info($"[INIT] 地图可玩座位 {seats.Count} 个（{string.Join(" ", seats.ConvertAll(p => $"P{p.Id}/{RaceName(p.Race)}"))}），"
            + $"本局参战 {active.Count} 个：{string.Join(" ", active.ConvertAll(id => $"P{id}"))}");
    }

    /// <summary>
    /// 同盟来自 w3i 的 forces（同一 force 且带 AlliedFlag），没有 forces 时退回玩家的 ally 位掩码。
    /// 客户端 GetPlayerAlliance 读的就是这份初始状态。
    /// </summary>
    private void BuildAlliances()
    {
        State.Sim.AllyMasks.Clear();
        State.Sim.VisionMasks.Clear();
        State.Sim.ControlMasks.Clear();
        State.Sim.AlliedVictory.Clear();

        if (State.Sim.Teams.Count > 0)
        {
            foreach (List<int> team in State.Sim.Teams)
            {
                int mask = 0;
                foreach (int id in team) mask |= 1 << id;
                foreach (int id in team)
                {
                    State.Sim.AllyMasks[id] = mask;
                    State.Sim.VisionMasks[id] = mask;
                    if (team.Count > 1) State.Sim.AlliedVictory.Add(id);
                }
            }
            var lobby = new List<string>();
            foreach (List<int> team in State.Sim.Teams)
            {
                if (team.Count > 1) lobby.Add(string.Join("+", team.ConvertAll(id => $"P{id}")));
            }
            Log.Info(lobby.Count > 0 ? $"[INIT] 大厅队伍：{string.Join(" | ", lobby)}" : "[INIT] 大厅队伍：无（各自为战）");
            return;
        }

        if (State.Visual.World.Entity.Map.Entity.Info != null && State.Visual.World.Entity.Map.Entity.Info.Value.Forces.Count > 0)
        {
            foreach (MapForceInfo force in State.Visual.World.Entity.Map.Entity.Info.Value.Forces)
            {
                bool allied = (force.Flags & MapForceInfo.AlliedFlag) != 0;
                bool vision = (force.Flags & MapForceInfo.SharedVisionFlag) != 0;
                bool control = (force.Flags & MapForceInfo.SharedControlFlag) != 0;
                bool victory = (force.Flags & MapForceInfo.AlliedVictoryFlag) != 0;
                if (!allied && !vision && !control && !victory) continue;
                foreach (MapPlayerInfo player in State.Visual.World.Entity.Map.Entity.Players)
                {
                    if (!force.ContainsPlayer(player.Id)) continue;
                    int mask = (int)force.PlayerMask;
                    if (allied) State.Sim.AllyMasks[player.Id] = MergeMask(State.Sim.AllyMasks, player.Id, mask);
                    if (vision) State.Sim.VisionMasks[player.Id] = MergeMask(State.Sim.VisionMasks, player.Id, mask);
                    if (control) State.Sim.ControlMasks[player.Id] = MergeMask(State.Sim.ControlMasks, player.Id, mask);
                    if (victory) State.Sim.AlliedVictory.Add(player.Id);
                }
            }
        }

        // 注意：w3i 的 allyLow/allyHigh 是 AI 的盟友优先级位，不是同盟关系。
        // 实测海龟岛 FFA 每人是「自己那一位」（P0=8/P1=4/P2=2/P3=1，位序还是反的），
        // 拿来判定同盟会把 FFA 误判成盟友，所以只用 forces 与大厅 --teams。

        var groups = new List<string>();
        foreach (MapForceInfo force in State.Visual.World.Entity.Map.Entity.Info?.Forces ?? new List<MapForceInfo>())
        {
            if ((force.Flags & MapForceInfo.AlliedFlag) == 0) continue;
            var members = new List<string>();
            foreach (MapPlayerInfo player in State.Visual.World.Entity.Map.Entity.Players)
            {
                if (force.ContainsPlayer(player.Id) && IsActivePlayer(player.Id)) members.Add($"P{player.Id}");
            }
            if (members.Count > 1) groups.Add(string.Join("+", members));
        }
        Log.Info(groups.Count > 0
            ? $"[INIT] 同盟队伍：{string.Join(" | ", groups)}"
            : "[INIT] 同盟队伍：无（各自为战）");
    }

    /// <summary>对局层同盟判定：同队(true)、野怪互不攻击、中立被动不参战。</summary>
    public bool AreAllied(int a, int b)
    {
        if (a == b) return true;
        if (a == MeleeRules.PlayerNeutralHostile && b == MeleeRules.PlayerNeutralHostile) return true;
        if (a is MeleeRules.PlayerNeutralHostile or MeleeRules.PlayerNeutralPassive) return false;
        if (b is MeleeRules.PlayerNeutralHostile or MeleeRules.PlayerNeutralPassive) return false;
        if (State.Sim.AllyMasks.TryGetValue(a, out int mask) && (mask & (1 << b)) != 0) return true;
        return false;
    }

    /// <summary>doo 里的 owner 是 0..23 的玩家号，超范围只收到最后一个座位，不再折到中立段。</summary>
    internal static int PlacementOwner(uint owner, int seatCount)
    {
        return (int)Math.Min(owner, (uint)(seatCount > 0 ? seatCount - 1 : 0));
    }

    /// <summary>电脑托管：有内务 AI、且不是本地观察者。</summary>
    private bool IsComputerPlayer(int player)
    {
        if (player == State.Sim.ViewPlayer) return false;
        return Slot(player)?.Ai == true;
    }

    private static string RaceName(int race)
    {
        return race switch
        {
            1 => "人",
            2 => "兽",
            3 => "亡",
            4 => "暗夜",
            _ => $"种族{race}",
        };
    }

    private string PlayerName(int player)
    {
        string mirror = EtPlayer(player)?.Name;
        if (!string.IsNullOrWhiteSpace(mirror)) return mirror;
        if (State.Sim.PlayerNames.TryGetValue(player, out string name) && !string.IsNullOrWhiteSpace(name)) return name;
        return $"P{player}";
    }

    private static int MergeMask(Dictionary<int, int> masks, int key, int bits)
    {
        masks.TryGetValue(key, out int mask);
        return mask | bits;
    }

    /// <summary>有向玩家关系位：0 结盟 / 5 共享视野 / 6、7 共享单位（客户端 GetPlayerAlliance）。</summary>
    internal bool PlayerAlliance(int source, int target, int type)
    {
        if (source is < 0 or > 23 || target is < 0 or > 23) return false;
        Dictionary<int, int> masks = type switch
        {
            0 => State.Sim.AllyMasks,
            5 => State.Sim.VisionMasks,
            6 or 7 => State.Sim.ControlMasks,
            _ => null,
        };
        return masks != null && masks.TryGetValue(source, out int mask) && (mask & (1 << target)) != 0;
    }

    private void SetPlayerAllianceState(int source, int target, int type, bool enabled)
    {
        if (source is < 0 or > 23 || target is < 0 or > 23 || source == target) return;
        Dictionary<int, int> masks = type switch
        {
            0 => State.Sim.AllyMasks,
            5 => State.Sim.VisionMasks,
            6 or 7 => State.Sim.ControlMasks,
            _ => null,
        };
        if (masks == null) return;
        WriteMask(masks, source, target, enabled);
        WriteMask(masks, target, source, enabled);
        SendAlliance(ET.War3AllianceKind.SetAlliance, source, target, type, enabled, 0, 0);
    }

    private static void WriteMask(Dictionary<int, int> masks, int owner, int other, bool enabled)
    {
        masks.TryGetValue(owner, out int mask);
        masks[owner] = enabled ? mask | (1 << other) : mask & ~(1 << other);
    }

    private void SetPlayerAlliedVictory(bool enabled)
    {
        if (enabled) State.Sim.AlliedVictory.Add(State.Sim.ViewPlayer);
        else State.Sim.AlliedVictory.Remove(State.Sim.ViewPlayer);
        SendAlliance(ET.War3AllianceKind.AlliedVictory, State.Sim.ViewPlayer, State.Sim.ViewPlayer, 0, enabled, 0, 0);
    }

    private AllianceDialogFrame.Snapshot? ReadAllianceSnapshot()
    {
        var slots = new List<AllianceDialogFrame.SlotView>();
        foreach (MapPlayerInfo player in State.Visual.World.Entity.Map.Entity.Players)
        {
            if (player.Id is < 0 or > 11) continue;
            if (!MeleeRules.IsPlayingController(player.Controller)) continue;
            PlayerSlot slot = player.Id < State.PlayerSlots.Length ? State.PlayerSlots[player.Id].Entity : null;
            slots.Add(new AllianceDialogFrame.SlotView(player.Id, PlayerName(player.Id), player.Id,
                EtPlayer(player.Id)?.Active ?? State.Sim.Active.Contains(player.Id),
                DisplayPlayerAlliance(player.Id, State.Sim.ViewPlayer, 0),
                DisplayPlayerAlliance(player.Id, State.Sim.ViewPlayer, 5),
                DisplayPlayerAlliance(player.Id, State.Sim.ViewPlayer, 6),
                slot != null ? GoldOf(slot.Id) : 0, slot != null ? LumberOf(slot.Id) : 0));
        }
        PlayerSlot local = State.Sim.ViewPlayer < State.PlayerSlots.Length ? State.PlayerSlots[State.Sim.ViewPlayer].Entity : null;
        return new AllianceDialogFrame.Snapshot(State.Sim.ViewPlayer, slots,
            EtPlayer(State.Sim.ViewPlayer)?.AlliedVictory ?? State.Sim.AlliedVictory.Contains(State.Sim.ViewPlayer),
            GoldOf(State.Sim.ViewPlayer), LumberOf(State.Sim.ViewPlayer),
            GameplayConfig().TradingIncSmall, GameplayConfig().TradingIncLarge);
    }

    /// <summary>成对转移：本地 → 目标（负数表示目标 → 本地），两侧同时按实际量结算。</summary>
    private void TransferPlayerResource(int target, int stateId, int delta)
    {
        if (stateId is not (1 or 2) || delta == 0) return;
        PlayerSlot local = State.Sim.ViewPlayer < State.PlayerSlots.Length ? State.PlayerSlots[State.Sim.ViewPlayer].Entity : null;
        PlayerSlot dest = target >= 0 && target < State.PlayerSlots.Length ? State.PlayerSlots[target].Entity : null;
        if (local == null || dest == null || ReferenceEquals(local, dest)) return;
        SendAlliance(ET.War3AllianceKind.Transfer, local.Id, dest.Id, 0, false, stateId, delta);
    }
}
