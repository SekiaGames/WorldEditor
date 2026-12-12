using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


[EnableClass]
public sealed partial class JassGameNatives
{
    internal readonly List<Ability> ActiveItemCasts = new();

    internal float ClockScale = 1f;
    internal EntityRef<TimerRef> ExpiredTimer;
    bool _forceCinematicSubtitles;
    internal bool ForceCinematicSubtitlesValue
    {
        get => _forceCinematicSubtitles;
        set => _forceCinematicSubtitles = value;
    }

    internal readonly HashSet<int> InfiniteManaCheatPlayers = new();
    internal readonly Dictionary<int, float> CheatConstructionSpeedMultipliers = new();
    internal readonly Dictionary<(int Player, int Resource), int> PillageResourceTenths = new();

    internal readonly Dictionary<int, int> GoldLostToUpkeep = new();
    internal readonly Dictionary<string, string> LocalizedStrings = new(StringComparer.Ordinal);
    internal readonly Dictionary<int, string> RawcodeCache = new();
    internal string[] HeroDeathFormats;
    internal readonly Dictionary<(int Player, int State), int> ObservedPlayerFoodEvents = new();
    internal readonly Dictionary<int, int> ObservedFoodSupplyByPlayer = new();
    internal readonly Dictionary<int, int> ScriptFoodUsedOffsets = new();
    internal TerrainGrid TreeBlightTerrain;
    internal TerrainGrid TreeBlightEventTerrain;
    internal int TreeBlightVersion = -1;
    internal readonly List<int> BlightTreeCandidates = new();
    internal double TimeOfDayScale = 1.0;
    internal bool TimeOfDaySuspended;

    public int LocalPlayerId => JassPlayerSetupSystem.LocalPlayerId(this);

    public int TrackedInventoryOwners => War3ItemOps.InventoryOwnerCount(World);

    public bool TrySpendResources(int playerId, int gold, int lumber)
    {
        if (!CanSpendResources(playerId, gold, lumber, out _)) return false;
        this.AddResources(playerId, -gold, -lumber);
        return true;
    }

    internal bool CanSpendResources(int playerId, int gold, int lumber, out string error)
    {
        error = null;
        PlayerState current = Player(playerId);
        if (current.Gold < gold)
        {
            error = "金币不足。";
            return false;
        }
        if (current.Lumber < lumber)
        {
            error = "木材不足。";
            return false;
        }
        return true;
    }

    public void RefundResources(int playerId, int gold, int lumber)
    {
        this.AddResources(playerId, gold, lumber);
    }
}
