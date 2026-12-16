﻿using System;
using System.Collections.Generic;
using ET.OpenWC3.War3Formats.Jass;
using ET.OpenWC3.Game;

namespace ET.OpenWC3;

[EnableClass]
public sealed partial class World
{
    public const float TickSeconds = 0.05f;
    internal WorldBinding _binding;
    [StaticField]
    internal static readonly HashSet<string> PrimaryWorkerTypes = new(
        StringComparer.OrdinalIgnoreCase) { "hpea", "opeo", "uaco", "ewsp" };

    public World(int seed)
    {
        ET.OpenWC3.Pathing.PathingHooks.Install();
        _binding.Seed = seed;
    }
}
