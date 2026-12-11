using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly Dictionary<(int Player, int Resource), int> _pillageResourceTenths = new();

    public void StoreScriptPlayerState(int playerId, int stateId, int value)
    {
        PlayerState state = Player(playerId);
        if (stateId is 1 or 2)
        {
            int tenths = unchecked(value * 10);
            if ((uint)tenths > 10000000u) tenths = tenths < 0 ? 0 : 10000000;
            value = tenths / 10;
            var key = (playerId, stateId);
            if (tenths % 10 == 0) _pillageResourceTenths.Remove(key);
            else _pillageResourceTenths[key] = tenths % 10;
        }
        if (stateId == 5) _scriptFoodUsedOffsets[playerId] = unchecked(value - CurrentUnitFoodUsed(playerId));
        state.States[stateId] = value;
    }

    public void AwardPillageResource(int playerId, int resource, int gross)
    {
        if (gross <= 0 || resource is not (1 or 2)) return;
        long amount = (long)gross * 10;
        long remaining = amount;
        for (int other = 0; other < 12 && remaining > 0; other++)
        {
            if (other == playerId) continue;
            int tax = PlayerTaxRate(playerId, other, resource);
            long diverted = Math.Min(remaining, amount * Math.Clamp(tax, 0, 100) / 100);
            if (diverted <= 0) continue;
            CreditPillageTenths(other, resource, diverted);
            remaining -= diverted;
        }
        long upkeep = PillageUpkeepTenths(playerId, resource, amount);
        AddPillageTenths(playerId, resource, Math.Max(0, remaining - upkeep));
    }

    int PlayerTaxRate(int sourcePlayerId, int otherPlayerId, int resource) => 0;

    long PillageUpkeepTenths(int playerId, int resource, long amount)
    {
        PlayerState player = Player(playerId);
        float fraction = player.States.TryGetValue(resource == 1 ? 11 : 12, out int explicitRate)
            ? Math.Clamp(explicitRate, 0, 100) / 100f
            : resource == 1
                ? 1f - (World?.GameplayConfig ?? War3GameplayConfig.Default).GoldIncomeFactor(CurrentFoodUsed(playerId))
                : 0f;
        return amount * (long)Math.Round(fraction * 100) / 100;
    }

    void CreditPillageTenths(int playerId, int resource, long amount)
    {
        if (amount <= 0) return;
        AddPillageTenths(playerId, resource, amount - PillageUpkeepTenths(playerId, resource, amount));
    }

    void AddPillageTenths(int playerId, int resource, long amount)
    {
        if (amount <= 0) return;
        var key = (playerId, resource);
        long total = amount + _pillageResourceTenths.GetValueOrDefault(key);
        _pillageResourceTenths[key] = (int)(total % 10);
        int credited = (int)Math.Min(int.MaxValue, total / 10);
        if (credited <= 0) return;
        PlayerState player = Player(playerId);
        int current = player.States.GetValueOrDefault(resource);
        int added = Math.Min(credited, Math.Max(0, 1000000 - current));
        if (added <= 0)
        {
            _pillageResourceTenths[key] = 0;
            return;
        }
        AddResources(playerId, resource == 1 ? added : 0, resource == 2 ? added : 0);
        if (current + added >= 1000000) _pillageResourceTenths[key] = 0;
    }

    public void CreditTransmuteGold(int playerId, int gross)
    {
        float factor = (World.GameplayConfig)
            .GoldIncomeFactor(CurrentFoodUsed(playerId));
        int credited = (int)Math.Clamp(Math.Floor(gross * (double)factor),
            0, int.MaxValue);
        if (credited <= 0) return;
        AddResources(playerId, credited, 0);
        FirePlayerStateEvents(playerId, 1);
    }

    public void AwardTransmuteResources(UnitLegacy source, UnitLegacy victim, int gold, int lumber, bool allowBounty)
    {
        if (victim?.IsIllusion != false) return;
        if (allowBounty && TryRollKillBounty(victim, source,
                out int bountyGold, out int bountyLumber))
        {
            gold = SaturatingAdd(gold, bountyGold);
            lumber = SaturatingAdd(lumber, bountyLumber);
        }
        AwardFeedbackResources(source, victim, gold, lumber);
    }

    void AwardFeedbackResources(UnitLegacy receiver, UnitLegacy anchor, int gold, int lumber)
    {
        if (receiver == null) return;
        foreach ((int State, int Amount) entry in new[] { (1, gold), (2, lumber) })
        {
            if (entry.Amount <= 0) continue;
            AwardPillageResource(receiver.PlayerId, entry.State, entry.Amount);
            FirePlayerStateEvents(receiver.PlayerId, entry.State);
        }
        if (anchor != null && CanPlayerControl(LocalPlayerId, receiver, advanced: true))
            FloatingText.ShowBounty(anchor, gold != 0 ? gold : lumber, lumber: gold == 0);
    }

    bool TryRollKillBounty(UnitLegacy killed, UnitLegacy killer, out int gold, out int lumber)
    {
        gold = lumber = 0;
        if (killed == null || killer == null || killed.IsIllusion
            || killed.PlayerId == killer.PlayerId
            || PlayerAllied(killer.PlayerId, killed.PlayerId)) return false;
        PlayerState defeated = Player(killed.PlayerId);
        if (defeated.States.TryGetValue(7, out int givesBounty)
            ? givesBounty == 0 : killed.PlayerId != 12) return false;
        gold = RollResourceBounty(killed.GoldBountyBase, killed.GoldBountyDice,
            killed.GoldBountySides);
        lumber = RollResourceBounty(killed.LumberBountyBase, killed.LumberBountyDice,
            killed.LumberBountySides);
        return gold > 0 || lumber > 0;
    }

    int RollResourceBounty(int baseAmount, int dice, int sides)
    {
        long amount = Math.Max(0, baseAmount);
        if (sides > 0)
            for (int index = 0; index < Math.Max(0, dice); index++)
                amount += (World?.Rng ?? new Random()).Next(1, sides + 1);
        return (int)Math.Min(int.MaxValue, amount);
    }
}
