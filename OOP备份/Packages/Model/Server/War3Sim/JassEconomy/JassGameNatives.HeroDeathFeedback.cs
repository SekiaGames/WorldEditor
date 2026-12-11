﻿using System;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    string[] _heroDeathFormats;

    public void ShowHeroDeathMessage(UnitLegacy hero, int recipient)
    {
        if (hero == null) return;
        if (_heroDeathFormats == null)
        {
            string format = "%s（%s等级 %d）已经阵亡。";
            _heroDeathFormats = format.Split(',');
        }
        int color = Player(hero.PlayerId).Color;
        uint rgb = (uint)color < (uint)ChatPlayerColors.Length
            ? ChatPlayerColors[color] : 0xffffff;
        string proper = hero.HeroProperNameOverride ?? ResolveHeroProperName(hero);
        string[] values =
        {
            $"|cff{rgb:x6}{proper} |r",
            hero.Name,
            (hero.GetAbility<Hero>()?.HeroLevel ?? 1)
                .ToString(CultureInfo.InvariantCulture),
        };
        int race = Math.Max(0, RaceFromPreference(Player(recipient).RacePreference) - 1);
        string template = _heroDeathFormats[Math.Min(race, _heroDeathFormats.Length - 1)];
        int index = 0;
        string text = Regex.Replace(template, "%[sd]",
            _ => values[Math.Min(index++, 2)]);
        DisplayTimedTextToPlayer(recipient, 0, 0, 10, text);
    }

    string ResolveHeroProperName(UnitLegacy unit)
    {
        string configured = Objects?.Get(unit.TypeId)?.GetString("Propernames", "") ?? "";
        string proper = configured.Split(',', StringSplitOptions.RemoveEmptyEntries
            | StringSplitOptions.TrimEntries).FirstOrDefault();
        return string.IsNullOrWhiteSpace(proper) ? unit.Name
            : Objects.ResolveString(proper);
    }

    static int RaceFromPreference(int preference)
    {
        if ((preference & 1) != 0) return 1;
        if ((preference & 2) != 0) return 2;
        if ((preference & 4) != 0) return 4;
        if ((preference & 8) != 0) return 3;
        if ((preference & 16) != 0) return 5;
        return 7;
    }
}