using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using ET.WorldEditor.Game.UI;
using ET.Fdf;

namespace ET.WorldEditor.Game
{

public sealed partial class War3GameScene
{

    // 视口外剔除余量(px)：覆盖阴影偏移与锚点/估算宽度误差，避免边缘误裁。
    private const float FloatTextCullMargin = 48f;

    /// <summary>普通伤害数字（客户端默认关；暴击始终显示）。</summary>

    
    private void ShowMissFloat(Unit attacker) => State.Visual.FloatingTexts.Entity?.ShowMiss(attacker);

    private void ShowManaBurnFloat(Unit target, float drained) => State.Visual.FloatingTexts.Entity?.ShowManaBurn(target, drained);

    /// <summary>
    /// 世界层飘字投影（客户端 Ui.BuildTextTagViews）：每帧把模拟层的飘字投影成屏幕空间文字，
    /// 交给 HUD 在所有界面之前绘制。字号按帧缓冲高度换算，拉远镜头不跟着缩小。
    /// </summary>
    private void UpdateWorldText()
    {
        Camera3D camera = State.Visual.Camera?.Camera;
        if (camera == null || State.Visual.World.Entity.NewHud == null)
        {
            State.Visual.World.Entity.NewHud?.RenderWorldText(null);
            return;
        }

        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;
        float scaleY = viewport.Y / War3UiViewport.DesignHeight;

        List<TextTagFrame.TagView> views = State.Visual.TextTagViews;
        views.Clear();


        List<ET.War3WorldEffectInfo> effects = ClientScene.Entity?
            .GetComponent<ET.Client.War3VisualWorldComponent>()?.Effects;
        if (effects != null)
        {
            for (int index = 0; index < effects.Count; index++)
            {
                ET.War3WorldEffectInfo effect = effects[index];
                if (effect.Kind != (int)ET.War3WorldEffectKind.TextTag) continue;
                if (!effect.Visible || effect.Suspended || string.IsNullOrEmpty(effect.Text)) continue;
                var point = new Vector3(-effect.X, StatusBarHeightAt(-effect.X, effect.Y) + effect.Height,
                    effect.Y);
                if (camera.IsPositionBehind(point)) continue;
                System.Numerics.Vector2 ui = State.Visual.World.Entity.NewHud.ScreenToUi(camera.UnprojectPosition(point));
                float alpha = 1f;
                if (effect.LifeSpan > 0f && effect.LifeSpan > effect.Fadepoint && effect.Age >= effect.Fadepoint)
                    alpha = Mathf.Clamp(1f - (effect.Age - effect.Fadepoint) / (effect.LifeSpan - effect.Fadepoint),
                        0f, 1f);
                if (alpha <= 0f) continue;
                views.Add(new TextTagFrame.TagView
                {
                    ScreenX = ui.X,
                    ScreenY = ui.Y,
                    Text = effect.Text,
                    FontSize = TextTagFrame.FontLineHeight(effect.Scale, (int)viewport.Y, scaleY),
                    Alignment = TextAlignment.Left,
                    Color = new System.Numerics.Vector4(effect.ColorR, effect.ColorG, effect.ColorB,
                        effect.ColorA * alpha),
                });
            }
        }

        foreach (EntityRef<FloatingText> reference in State.Visual.FloatingTexts.Entity.Items)
        {
            FloatingText text = reference.Entity;
            if (text == null) continue;
            if (text == null || string.IsNullOrEmpty(text.Text)) continue;
            // 普通伤害数字受「伤害数字显示」和迷雾两道门禁；其它反馈位置固定，只做视口剔除。
            if (text.OrdinaryDamage && (!State.Settings.ShowDamageNumbers || !IsAudible(text.Pos))) continue;

            var point = new Vector3(text.Pos.X, text.WorldHeight, text.Pos.Z);
            if (camera.IsPositionBehind(point)) continue;
            Vector2 screen = camera.UnprojectPosition(point);
            System.Numerics.Vector2 ui = State.Visual.World.Entity.NewHud.ScreenToUi(screen);
            float screenX = ui.X + text.OffsetX
                + (text.Style?.Velocity.X ?? 0f) * text.Age * War3UiViewport.DesignWidth / .8f;
            float screenY = ui.Y
                - text.Age * (text.Style != null
                    ? text.Style.Velocity.Y * War3UiViewport.DesignHeight / .6f
                    : 30f);
            float fontSize = text.Style != null
                ? TextTagFrame.FontLineHeight(text.Style.Height, (int)viewport.Y, scaleY)
                : 24f;

            // 锚点在文字左下角(向上、向右展开)；宽度只用于剔除，估大不影响观感。
            float estimatedWidth = System.Math.Max(40f, text.Text.Length * fontSize * .75f) + FloatTextCullMargin;
            if (screenX > War3UiViewport.DesignWidth + FloatTextCullMargin
                || screenX + estimatedWidth < -FloatTextCullMargin
                || screenY < -FloatTextCullMargin
                || screenY - fontSize > War3UiViewport.DesignHeight + FloatTextCullMargin) continue;

            views.Add(new TextTagFrame.TagView
            {
                ScreenX = screenX,
                ScreenY = screenY,
                Text = text.Text,
                FontSize = fontSize,
                Alignment = TextAlignment.Left,
                Color = new System.Numerics.Vector4(text.Color.R, text.Color.G, text.Color.B, text.Alpha),
            });
        }
        State.Visual.World.Entity.NewHud.RenderWorldText(views);
    }
}
}
