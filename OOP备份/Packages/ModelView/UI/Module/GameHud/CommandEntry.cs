using Godot;
using ET.Fdf;

namespace ET.Client
{
    [EnableClass]
    public sealed class CommandEntry
    {
        public string Id;
        public string Name;
        public string Cost;
        public int[] TooltipCosts;
        public bool StructuredCostOnly;
        public string Tooltip;
        public Texture2D Icon;
        public bool Enabled = true;
        public bool Active;
        public int SlotIndex = -1;
        public string Hotkey = "";
        public UiCommandKind Kind = UiCommandKind.Ability;
        public string Payload = "";
        public System.Action Action;
        public System.Action RightAction;
        public bool Routed;
        public float CooldownRemaining;
        public float CooldownTotal;
        public float CooldownRatio = -1f;
        public uint IconTint = uint.MaxValue;
        public bool SupportsAutoCast;
        public UiNativeCommandBinding NativeBinding;
        public double CooldownEnd;
        public int Charges;
        public int MaxCharges;
        public string Overlay;

        public static int[] Costs(int mana, int gold, int lumber, int supply)
        {
            if (mana <= 0 && gold <= 0 && lumber <= 0 && supply <= 0) return null;
            return new[]
            {
                Mathf.Max(0, mana), Mathf.Max(0, gold), Mathf.Max(0, lumber), Mathf.Max(0, supply),
            };
        }
    }

    public struct QueueEntry
    {
        public Texture2D Icon;
        public string Name;
        public float Remaining;
        public float Total;
        public string Action;
        public bool ShowsQueueFrame;
    }
}