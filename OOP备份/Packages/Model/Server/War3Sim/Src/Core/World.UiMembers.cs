﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class World
{
    internal War3UiMemberIndexState UiMemberIndex =>
        WorldEntityState?.GetComponent<War3UiMemberIndexState>()
        ?? WorldEntityState?.AddComponent<War3UiMemberIndexState>();
    internal int UiMemberIndexRebuildCount { get => UiMemberIndex?.UiMemberIndexRebuildCount ?? 0; private set { if (UiMemberIndex is { } state) state.UiMemberIndexRebuildCount = value; } }

    // Collection subscriptions also cover Units.Add before Spawn, when a unit
    // has no World back-reference. Duplicate members subscribe only once.
    void UiClassificationChanged(UnitLegacy _) => UiMemberIndex.UiClassificationDirty = true;

    void EnsureUiMembers()
    {
        if (!UiMemberIndex.UiClassificationDirty && UiMemberIndex.UiMemberCollectionVersion == UnitCollectionVersion) return;
        UiMemberIndex.UiHeroes.Clear();
        UiMemberIndex.UiWorkers.Clear();
        for (int i = 0; i < Units.Count; i++)
        {
            UnitLegacy unit = Units[i];
            if (unit.IsHero) UiMemberIndex.UiHeroes.Add(unit);
            if (unit.Is(Classification.Peon)) UiMemberIndex.UiWorkers.Add(unit);
        }
        UiMemberIndex.UiMemberCollectionVersion = UnitCollectionVersion;
        UiMemberIndex.UiClassificationDirty = false;
        UiMemberIndexRebuildCount++;
    }

    // Only classification membership is cached. Owner/control, life, removal,
    // illusion/hide metadata and orders are checked by each UI consumer.
    // Rebuilding preserves world order and duplicate occurrences exactly.
    public IReadOnlyList<UnitLegacy> WorkerUiCandidates()
    { EnsureUiMembers(); return UiMemberIndex.UiWorkers; }
}
