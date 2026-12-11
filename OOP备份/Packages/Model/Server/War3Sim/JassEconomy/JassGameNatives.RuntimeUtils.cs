using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public static int ToFourCC(string s) => FourCC(s);

    static int FourCC(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int value = 0;
        for (int index = 0; index < 4; index++)
            value = value << 8 | (index < s.Length ? s[index] : ' ');
        return value;
    }

    string Rawcode(int raw)
    {
        if (_rawcodeCache.TryGetValue(raw, out string cached)) return cached;
        cached = string.Create(4, raw, static (chars, value) =>
        {
            chars[0] = (char)((value >> 24) & 0xFF);
            chars[1] = (char)((value >> 16) & 0xFF);
            chars[2] = (char)((value >> 8) & 0xFF);
            chars[3] = (char)(value & 0xFF);
        });
        _rawcodeCache[raw] = cached;
        return cached;
    }

    static int OrderId(string name) => JassOrderIds.Of(name);

    static int ItemTypeId(string itemClass) => (itemClass ?? "").Trim().ToLowerInvariant() switch
    {
        "permanent" => 0, "charged" => 1, "powerup" => 2, "artifact" => 3,
        "purchasable" => 4, "campaign" => 5, "miscellaneous" or "misc" => 6, _ => 7,
    };

    string ResolveUiText(string value) => Objects?.ResolveString(value) ?? value ?? "";

    static (int R, int G, int B, int A) Rgba(int r, int g, int b, int a) =>
        (Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255),
            Math.Clamp(a, 0, 255));

    readonly Dictionary<int, string> _rawcodeCache = new();
}