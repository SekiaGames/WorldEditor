﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class World
{
    readonly List<UnitLegacy> _uiHeroes = new();
    readonly List<UnitLegacy> _uiWorkers = new();
    long _uiMemberCollectionVersion = -1;
    bool _uiClassificationDirty = true;
    Action<UnitLegacy> _uiClassificationChanged;
    internal int UiMemberIndexRebuildCount { get; private set; }

    // Collection subscriptions also cover Units.Add before Spawn, when a unit
    // has no World back-reference. Duplicate members subscribe only once.
    void UiClassificationChanged(UnitLegacy _) => _uiClassificationDirty = true;

    void EnsureUiMembers()
    {
        if (!_uiClassificationDirty && _uiMemberCollectionVersion == UnitCollectionVersion) return;
        _uiHeroes.Clear();
        _uiWorkers.Clear();
        for (int i = 0; i < Units.Count; i++)
        {
            UnitLegacy unit = Units[i];
            if (unit.IsHero) _uiHeroes.Add(unit);
            if (unit.Is(Classification.Peon)) _uiWorkers.Add(unit);
        }
        _uiMemberCollectionVersion = UnitCollectionVersion;
        _uiClassificationDirty = false;
        UiMemberIndexRebuildCount++;
    }

    // Only classification membership is cached. Owner/control, life, removal,
    // illusion/hide metadata and orders are checked by each UI consumer.
    // Rebuilding preserves world order and duplicate occurrences exactly.
    public IReadOnlyList<UnitLegacy> WorkerUiCandidates()
    { EnsureUiMembers(); return _uiWorkers; }
}
