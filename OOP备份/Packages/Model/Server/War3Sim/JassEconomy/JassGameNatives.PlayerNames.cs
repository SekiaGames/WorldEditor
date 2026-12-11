using System;
using System.Collections.Generic;
using System.Globalization;
using ET.OpenWC3.War3Formats.Jass;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly Dictionary<string, string> _localizedStrings = new(StringComparer.Ordinal);

    public void SetLocalizedString(string key, string value)
    {
        if (!string.IsNullOrEmpty(key)) _localizedStrings[key] = value ?? "";
    }

    public void AssignPlayerName(PlayerState player, string text)
    {
        if (player == null) return;
        string resolved = Objects?.ResolveString(text) ?? text;
        player.Name = resolved == null ? null
            : JassStringEncoding.Decode(JassStringEncoding.Encode(resolved));
    }

    public string ReadPlayerName(PlayerState player)
    {
        if (player == null) return null;
        if (string.IsNullOrEmpty(player.Name))
        {
            if (!_localizedStrings.TryGetValue("PLAYER", out string prefix)
                && !_localizedStrings.TryGetValue("WESTRING_PLAYER", out prefix))
                prefix = "Player";
            byte[] head = JassStringEncoding.Encode(prefix);
            byte[] tail = JassStringEncoding.Encode(" "
                + (player.Id + 1).ToString(CultureInfo.InvariantCulture));
            int size = Math.Min(31, head.Length + tail.Length);
            byte[] name = new byte[size];
            int first = Math.Min(size, head.Length);
            head.AsSpan(0, first).CopyTo(name);
            tail.AsSpan(0, size - first).CopyTo(name.AsSpan(first));
            player.Name = JassStringEncoding.Decode(name);
        }
        return player.Name;
    }
}