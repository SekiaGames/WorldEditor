using System;

namespace ET.OpenWC3.Game;

public sealed partial class JassGameNatives
{
    public static int ToFourCC(string s) => FourCC(s);

    internal static int FourCC(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int value = 0;
        for (int index = 0; index < 4; index++)
            value = value << 8 | (index < s.Length ? s[index] : ' ');
        return value;
    }

    internal static int OrderId(string name) => JassOrderIds.Of(name);

    static int ItemTypeId(string itemClass) => (itemClass ?? "").Trim().ToLowerInvariant() switch
    {
        "permanent" => 0, "charged" => 1, "powerup" => 2, "artifact" => 3,
        "purchasable" => 4, "campaign" => 5, "miscellaneous" or "misc" => 6, _ => 7,
    };

    static (int R, int G, int B, int A) Rgba(int r, int g, int b, int a) =>
        (Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255),
            Math.Clamp(a, 0, 255));
}
