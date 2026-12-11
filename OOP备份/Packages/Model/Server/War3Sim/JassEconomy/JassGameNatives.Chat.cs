using System;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    [StaticField]
    static readonly uint[] ChatPlayerColors =
    {
        0xff0303, 0x0042ff, 0x1ce6b9, 0x540081, 0xfffc00, 0xfe8a0e,
        0x20c000, 0xe55bb0, 0x959697, 0x7ebff1, 0x106246, 0x4e2a04,
    };

    public event Action<int, int, string> ScriptChatMessage;

    public void DisplayScriptChat(int playerId, int recipient, string text)
    {
        if (playerId < 0) return;
        string resolved = Objects?.ResolveString(text) ?? text ?? "";
        ScriptChatMessage?.Invoke(playerId, recipient, resolved);
    }

    public string FormatScriptChatMessage(int playerId, int recipient, string text)
    {
        string channel = recipient switch
        {
            0 => "所有人",
            1 => "盟友",
            2 => "观察者",
            3 => "私聊",
            _ => "聊天",
        };
        int color = Player(playerId).Color;
        uint rgb = (uint)color < (uint)ChatPlayerColors.Length
            ? ChatPlayerColors[color] : 0xffffff;
        return $"[{channel}] |cff{rgb:x6}{ReadPlayerName(Player(playerId))}|r: {text}";
    }
}