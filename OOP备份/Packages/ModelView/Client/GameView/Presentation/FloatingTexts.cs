using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ET.WorldEditor.Game;


[ComponentOf(typeof(Scene))]
public class FloatingTextsView : Entity, IAwake, IDestroy
{
    public readonly List<EntityRef<FloatingText>> Items = new();
}

/// <summary>
/// 世界飘字（伤害 / 暴击 / 未命中 / 资源 / 赏金）。数据只在模拟层累积，
/// 渲染由 UI 层的屏幕空间文字统一投影，脱离单位后不再跟随。
/// </summary>
[ChildOf(typeof(FloatingTextsView))]
public sealed class FloatingText : Entity, IAwake
{
    public Vector3 Pos;
    public string Text;
    public Color Color;
    public float Life = 0.9f, Age;
    public float OffsetX;
    public Unit VisibilityUnit;
    public War3FloatingTextStyle Style;
    public float WorldHeight = 80f;

    /// <summary>「伤害数字显示」开关产生的普通伤害数字，渲染侧据此做整类开关与迷雾门禁。</summary>
    public bool OrdinaryDamage;

    public float Alpha => Style == null
        ? Mathf.Clamp(1f - Age / Life, 0f, 1f)
        : Style.Alpha * (Age <= Style.FadeStart || Life <= Style.FadeStart
            ? 1f
            : Mathf.Clamp((Life - Age) / (Life - Style.FadeStart), 0f, 1f));

}

/// <summary>
/// UI\MiscData.txt 的 *Text 样式：颜色、速度、寿命、淡出点，字号取 UI\MiscUI.txt 的 *TextHeight。
/// Height 是归一化帧缓冲高度（不是 FDF 的 0.6 单位），渲染时再乘帧缓冲高度换算成像素。
/// </summary>
[EnableClass]
public sealed class War3FloatingTextStyle
{
    public Color Color { get; private set; } = new(1f, 0f, 0f);
    public float Alpha { get; private set; } = 1f;
    public Vector2 Velocity { get; private set; }
    public float Lifetime { get; private set; }
    public float FadeStart { get; private set; }
    public float Height { get; private set; } = .024f;

    public War3FloatingTextStyle(float velocityY, float lifetime, float fadeStart, Color? color = null,
        float alpha = 1f, float height = .024f)
    {
        Velocity = new Vector2(0f, velocityY);
        Lifetime = lifetime;
        FadeStart = fadeStart;
        Color = color ?? new Color(1f, 0f, 0f);
        Alpha = alpha;
        Height = height;
    }

    /// <summary>
    /// 按客户端的前缀约定读表：Misc.{前缀}Color / Velocity / Lifetime / FadeStart 在 UI\MiscData，
    /// Misc.{前缀}Height 在 UI\MiscUI。缺键保留经典 TFT 默认值。
    /// </summary>
    public static War3FloatingTextStyle Load(string prefix, float velocityY, float lifetime, float fadeStart,
        Color defaultColor, float defaultAlpha = 1f, float defaultHeight = .024f)
    {
        var style = new War3FloatingTextStyle(velocityY, lifetime, fadeStart, defaultColor,
            defaultAlpha, defaultHeight);
        if (GeneratedTexts.TryGet("UIMiscData", "Misc." + prefix + "Color", out string color))
            style.Read("Color", color);
        if (GeneratedTexts.TryGet("UIMiscData", "Misc." + prefix + "Velocity", out string velocity))
            style.Read("Velocity", velocity);
        if (GeneratedTexts.TryGet("UIMiscData", "Misc." + prefix + "Lifetime", out string life))
            style.Read("Lifetime", life);
        if (GeneratedTexts.TryGet("UIMiscData", "Misc." + prefix + "FadeStart", out string fade))
            style.Read("FadeStart", fade);
        if (GeneratedTexts.TryGet("UIMiscUI", "Misc." + prefix + "Height", out string height))
            style.Read("Height", height);
        return style;
    }

    public void Read(string property, string value)
    {
        string[] parts = value.Split(',');
        var numbers = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i])
                || !float.IsFinite(numbers[i])) return;

        switch (property)
        {
            case "Color" when numbers.Length == 4:
                Alpha = Math.Clamp(numbers[0] / 255f, 0f, 1f);
                Color = new Color(Math.Clamp(numbers[1] / 255f, 0f, 1f),
                    Math.Clamp(numbers[2] / 255f, 0f, 1f), Math.Clamp(numbers[3] / 255f, 0f, 1f));
                break;
            // 飘字按 velocity.x/y * age 换算屏幕偏移；第三个分量渲染侧不用。
            case "Velocity" when numbers.Length >= 2:
                Velocity = new Vector2(numbers[0], numbers[1]);
                break;
            case "Lifetime" when numbers.Length == 1: Lifetime = Math.Max(0f, numbers[0]); break;
            case "FadeStart" when numbers.Length == 1: FadeStart = Math.Max(0f, numbers[0]); break;
            case "Height" when numbers.Length == 1: Height = Math.Max(0f, numbers[0]); break;
        }
    }
}


[EnableClass]
public sealed class War3GameplayConfig
{
    [StaticField]
    public static War3GameplayConfig Default { get; } = new();

    // —— 飘字样式（UI\MiscData + UI\MiscUI）：默认值即经典 TFT，地图可在表里覆盖 ——
    public readonly War3FloatingTextStyle CriticalStrikeText =
        War3FloatingTextStyle.Load("CriticalStrikeText", .04f, 5f, 2f, new Godot.Color(1f, 0f, 0f));
    // 普通伤害数字是「伤害数字显示」开关的玩家设置，原版表里没有对应键，只有代码默认值。
    public readonly War3FloatingTextStyle OrdinaryDamageText =
        War3FloatingTextStyle.Load("OrdinaryDamageText", .03f, .9f, .4f, new Godot.Color(1f, 1f, 1f), 1f, .018f);
    public readonly War3FloatingTextStyle MissText =
        War3FloatingTextStyle.Load("MissText", .03f, 3f, 1f, new Godot.Color(1f, 0f, 0f));
    public readonly War3FloatingTextStyle ManaBurnText =
        War3FloatingTextStyle.Load("ManaBurnText", .04f, 5f, 2f, new Godot.Color(82f / 255f, 82f / 255f, 1f));
    public readonly War3FloatingTextStyle ShadowStrikeText =
        War3FloatingTextStyle.Load("ShadowStrikeText", .04f, 5f, 2f, new Godot.Color(160f / 255f, 1f, 0f));
    public readonly War3FloatingTextStyle GoldText =
        War3FloatingTextStyle.Load("GoldText", .03f, 2f, 1f, new Godot.Color(1f, 220f / 255f, 0f));
    public readonly War3FloatingTextStyle LumberText =
        War3FloatingTextStyle.Load("LumberText", .03f, 2f, 1f, new Godot.Color(0f, 200f / 255f, 80f / 255f));
    public readonly War3FloatingTextStyle BountyText =
        War3FloatingTextStyle.Load("BountyText", .03f, 3f, 2f, new Godot.Color(1f, 220f / 255f, 0f));
    // 原版档案里没有木材赏金的键，缺省即"零字号零透明度"——也就是不显示。
    public readonly War3FloatingTextStyle LumberBountyText =
        War3FloatingTextStyle.Load("LumberBountyText", 0f, 0f, 0f, new Godot.Color(0f, 0f, 0f), 0f, 0f);
}
