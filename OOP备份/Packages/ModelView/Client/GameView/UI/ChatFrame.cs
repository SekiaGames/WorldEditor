using Godot;
using System;
using System.Collections.Generic;
using NVector2 = System.Numerics.Vector2;
using NVector4 = System.Numerics.Vector4;
using ET.Fdf;
using M = ET.WorldEditor.Game.UI.WorldFrameTextMetrics;

namespace ET.WorldEditor.Game.UI;

[EnableClass]
public sealed class ChatFrame : UiContainer
{
    private const float InputWidth = 500f;
    private const float InputHeight = 20f;

private struct ChatLine
    {
        public string Text;
        public List<string> Rows;
        public float WrapWidth;
        public int WrapRevision;
        public double Expires;
        public double FadeStart;
        public List<StringFrame> Frames;
    }

    private readonly List<ChatLine> _messages = new();
    private readonly Stack<StringFrame> _pool = new();
    private readonly List<StringFrame> _visible = new();
    private readonly SolidColorFrame _inputBg;
    private readonly StringFrame _inputText;
    private readonly LineEdit _input;
    private readonly Node _inputHost;
    private readonly Func<System.Numerics.Vector2, Vector2> _uiToScreen;
    private IUiRenderDevice _device;
    private readonly EntityRef<War3ChatFrameState> _stateRef;

    private War3ChatFrameState State => _stateRef.Entity;
    private double _now;

    public bool InputActive => State.InputActive;

    public Action<string, bool> MessageSubmitted;

    public ChatFrame(Node inputHost, Func<System.Numerics.Vector2, Vector2> uiToScreen,
        War3ChatFrameState state) : base("Chat")
    {
        _stateRef = state;
        MouseTransparent = true;
        _uiToScreen = uiToScreen;
        _inputHost = inputHost;
        _inputBg = new SolidColorFrame("ChatInputBg", new NVector4(0f, 0f, 0f, 0.5f))
        {
            Visible = false,
        };
        _inputText = new StringFrame("ChatInput")
        {
            FontSize = M.ChatFont,
            Color = NVector4.One,
            VerticalAlignment = TextVerticalAlignment.Top,
            FontShadowColor = new NVector4(0f, 0f, 0f, 0.9f),
            FontShadowOffset = new NVector2(1.28f, -1.28f),
            MouseTransparent = true,
            Visible = false,
        };
        AddChild(_inputBg);
        AddChild(_inputText);

        _input = new LineEdit
        {
            Visible = true,
            Modulate = new Color(1f, 1f, 1f, 0f),
            Position = new Vector2(-100f, -100f),
            Size = new Vector2(2f, 2f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            MaxLength = 159,
        };
        _input.TextSubmitted += text => Send(text);
        _inputHost.AddChild(_input);
    }

    public int LineCount => _messages.Count;

    public void Add(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        var entry = new ChatLine
        {
            Text = line,
            Rows = new List<string>(),
            WrapWidth = -1f,
            WrapRevision = -1,
            FadeStart = -1,
            Frames = new List<StringFrame>(),
            Expires = Now() + M.BaseLifetimeSeconds + M.PerCharacterSeconds * line.Length,
        };
        _messages.Add(entry);
        while (_messages.Count > M.ChatHistoryLines)
        {
            Recycle(_messages[0]);
            _messages.RemoveAt(0);
        }
    }

    public void BeginInput(bool alliesOnly = false)
    {
        State.InputActive = true;
        State.AlliesOnly = alliesOnly;
        _input.Text = "";
        _input.GrabFocus();
        PositionInputRow();
    }

    public void CancelInput()
    {
        State.InputActive = false;
        State.AlliesOnly = false;
        _input.ReleaseFocus();
        _input.Text = "";
    }

    public void Update(float viewportWidth, float viewportHeight, IUiRenderDevice device)
    {
        _device = device;
        _now = Now();
        for (int index = _messages.Count - 1; index >= 0; index--)
        {
            ChatLine line = _messages[index];
            if (line.FadeStart < 0 && _now >= line.Expires)
            {
                line.FadeStart = _now;
                _messages[index] = line;
            }
            else if (line.FadeStart >= 0 && _now - line.FadeStart >= M.FadeSeconds)
            {
                Recycle(line);
                _messages.RemoveAt(index);
            }
        }

        Visible = _messages.Count > 0 || State.InputActive;
        Layout();
    }

    private void Layout()
    {
        if (!Visible) return;
        float step = MathF.Max(1f, UiFontScale.Apply(M.ChatFont));
        Reflow();
        int totalRows = 0;
        foreach (ChatLine line in _messages) totalRows += Mathf.Max(1, line.Rows.Count);
        while (_messages.Count > 0 && totalRows > M.ChatLines)
        {
            ChatLine oldest = _messages[0];
            totalRows -= Mathf.Max(1, oldest.Rows.Count);
            Recycle(oldest);
            _messages.RemoveAt(0);
        }

        _visible.Clear();
        float cursor = M.ChatBottom - 8f;
        for (int index = _messages.Count - 1; index >= 0; index--)
        {
            ChatLine entry = _messages[index];
            int rows = entry.Rows.Count;
            float alpha = entry.FadeStart >= 0
                ? Mathf.Clamp(1f - (float)((_now - entry.FadeStart) / M.FadeSeconds), 0f, 1f)
                : 1f;
            for (int row = rows - 1; row >= 0; row--)
            {
                StringFrame frame = RentFrame(entry, row);
                frame.Text = entry.Rows[row];
                frame.FontSize = M.ChatFont;
                frame.UseFontLineHeight = true;
                frame.Color = new NVector4(0.9f, 0.9f, 0.9f, alpha);
                frame.FontShadowColor = new NVector4(0f, 0f, 0f, 0.9f * alpha);
                frame.FontShadowOffset = new NVector2(1.28f, -1.28f);
                frame.RenderBounds = new UiRect(M.ChatLeft, cursor - step, M.ChatWidth, step);
                frame.Visible = true;
                _visible.Add(frame);
                cursor -= step;
            }
            HideExtraFrames(entry, rows);
        }

        _inputBg.Visible = State.InputActive;
        _inputText.Visible = State.InputActive;
        if (!State.InputActive) return;
        _inputBg.RenderBounds = new UiRect(M.ChatLeft, M.ChatBottom, InputWidth, InputHeight);
        _inputText.RenderBounds = new UiRect(M.ChatLeft + 8f, M.ChatBottom + 3f, InputWidth - 16f, step);
        _inputText.Text = "聊天: " + (_input.Text ?? "") + "_";
        PositionInputRow();
    }

    private void PositionInputRow()
    {
        if (_inputHost is not Control host || host.Size.X <= 0f || host.Size.Y <= 0f) return;
        if (_uiToScreen != null)
        {
            Vector2 topLeft = _uiToScreen(new NVector2(M.ChatLeft, M.ChatBottom));
            Vector2 bottomRight = _uiToScreen(new NVector2(M.ChatLeft + InputWidth, M.ChatBottom + InputHeight));
            _input.Position = topLeft;
            _input.Size = new Vector2(bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
            return;
        }
        _input.Position = new Vector2(M.ChatLeft * host.Size.X / War3UiViewport.DesignWidth,
            M.ChatBottom * host.Size.Y / War3UiViewport.DesignHeight);
        _input.Size = new Vector2(InputWidth * host.Size.X / War3UiViewport.DesignWidth,
            InputHeight * host.Size.Y / War3UiViewport.DesignHeight);
    }

    private void Reflow()
    {
        int revision = _device?.TextMeasurementRevision ?? -1;
        for (int index = 0; index < _messages.Count; index++)
        {
            ChatLine line = _messages[index];
            if (line.Rows.Count > 0 && line.WrapWidth == M.ChatWidth && line.WrapRevision == revision)
                continue;
            line.Rows = UiText.WrapToWidth(line.Text, M.ChatWidth, Measure);
            if (line.Rows.Count == 0) line.Rows.Add("");
            line.WrapWidth = M.ChatWidth;
            line.WrapRevision = revision;
            _messages[index] = line;
        }
    }

    private float Measure(string text)
    {
        float size = UiFontScale.Apply(M.ChatFont);
        return _device?.MeasureTextLineWidth(text, size) ?? EstimateWidth(text, size);
    }

    private static float EstimateWidth(string text, float size)
    {
        string plain = UiText.Strip(text);
        float width = 0f;
        foreach (char character in plain)
            width += character > 0x2e80 ? size : size * 0.55f;
        return width;
    }

    private StringFrame RentFrame(ChatLine line, int index)
    {
        while (line.Frames.Count <= index)
        {
            StringFrame frame = _pool.Count > 0 ? _pool.Pop() : NewRow();
            frame.Visible = false;
            line.Frames.Add(frame);
        }
        return line.Frames[index];
    }

    private static void HideExtraFrames(ChatLine line, int used)
    {
        for (int index = used; index < line.Frames.Count; index++) line.Frames[index].Visible = false;
    }

    private StringFrame NewRow()
    {
        var frame = new StringFrame($"ChatHistory{State.CreatedRows++}")
        {
            Color = new NVector4(0.9f, 0.9f, 0.9f, 1f),
            Alignment = TextAlignment.Left,
            VerticalAlignment = TextVerticalAlignment.Top,
            FontShadowColor = new NVector4(0f, 0f, 0f, 0.9f),
            FontShadowOffset = new NVector2(1.28f, -1.28f),
            MouseTransparent = true,
            Visible = false,
        };
        AddChild(frame);
        return frame;
    }

    private void Recycle(ChatLine line)
    {
        foreach (StringFrame frame in line.Frames)
        {
            frame.Visible = false;
            frame.Text = "";
            _pool.Push(frame);
        }
        line.Frames.Clear();
    }

    private void Send(string text)
    {
        string body = (text ?? "").Trim();
        if (body.Length == 0) return;
        MessageSubmitted?.Invoke(body, State.AlliesOnly);
        State.AlliesOnly = false;
    }

    private static double Now() => Time.GetTicksMsec() / 1000.0;
}