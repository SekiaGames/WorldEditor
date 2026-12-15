using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{

    [ChildOf(typeof(War3TimerRegistry))]
    public sealed class TimerRef : Entity, IAwake
    {
        public bool Removed;
        public float Remaining;
        public float Timeout;
        public float Elapsed;
        public bool Periodic;
        public bool Running;
        public long Firings;
    }

    [ChildOf(typeof(War3StockRegistry))]
    public sealed class StockEntry : Entity, IAwake
    {
        public bool Configured;
        public int TypeId;
        public int Current;
        public int Maximum;
        public float Restock;
        public float RestockTotal;
    }

    public readonly struct StockItemView
    {
        public readonly int TypeId;
        public readonly bool IsUnit;
        public readonly int Current;
        public readonly int Maximum;
        public readonly float Restock;
        public readonly float RestockTotal;

        public StockItemView(int TypeId, bool IsUnit, int Current, int Maximum,
            float Restock = 0f, float RestockTotal = 0f)
        {
            this.TypeId = TypeId;
            this.IsUnit = IsUnit;
            this.Current = Current;
            this.Maximum = Maximum;
            this.Restock = Restock;
            this.RestockTotal = RestockTotal;
        }
    }

    public readonly struct InventoryItemView
    {
        public readonly int Slot;
        public readonly int TypeId;
        public readonly string Name;
        public readonly int Charges;
        public readonly bool Droppable;
        public readonly bool Sellable;
        public readonly float Cooldown;
        public readonly object Identity;

        public InventoryItemView(int Slot, int TypeId, string Name, int Charges,
            bool Droppable, bool Sellable, float Cooldown = 0f, object Identity = null)
        {
            this.Slot = Slot;
            this.TypeId = TypeId;
            this.Name = Name;
            this.Charges = Charges;
            this.Droppable = Droppable;
            this.Sellable = Sellable;
            this.Cooldown = Cooldown;
            this.Identity = Identity;
        }
    }

    public readonly struct GroundItemView
    {
        public readonly int TypeId;
        public readonly string Name;
        public readonly Vec2 Position;
        public readonly bool Powerup;
        public readonly string ModelPath;
        public readonly float ModelScale;
        public readonly float SpawnAge;
        public readonly bool Departing;
        public readonly float DepartAge;
        public readonly object Identity;
        public readonly uint ColorArgb;

        public GroundItemView(int TypeId, string Name, Vec2 Position, bool Powerup,
            string ModelPath, float ModelScale, float SpawnAge = 0f,
            bool Departing = false, float DepartAge = 0f, object Identity = null,
            uint ColorArgb = 0xffffffff)
        {
            this.TypeId = TypeId;
            this.Name = Name;
            this.Position = Position;
            this.Powerup = Powerup;
            this.ModelPath = ModelPath;
            this.ModelScale = ModelScale;
            this.SpawnAge = SpawnAge;
            this.Departing = Departing;
            this.DepartAge = DepartAge;
            this.Identity = Identity;
            this.ColorArgb = ColorArgb;
        }
    }

    public enum PickupItemResult { None, Issued, InventoryFull }

    public readonly struct MinimapIconView
    {
        public readonly float X;
        public readonly float Y;
        public readonly byte Red;
        public readonly byte Green;
        public readonly byte Blue;
        public readonly string TexturePath;
        public readonly int FogState;

        public MinimapIconView(float X, float Y, byte Red, byte Green, byte Blue, string TexturePath, int FogState)
        {
            this.X = X;
            this.Y = Y;
            this.Red = Red;
            this.Green = Green;
            this.Blue = Blue;
            this.TexturePath = TexturePath;
            this.FogState = FogState;
        }
    }

    public readonly struct MinimapPingView
    {
        public readonly int Id;
        public readonly float X;
        public readonly float Y;
        public readonly float Remaining;
        public readonly float Duration;
        public readonly byte Red;
        public readonly byte Green;
        public readonly byte Blue;
        public readonly bool ExtraEffects;

        public MinimapPingView(int Id, float X, float Y, float Remaining, float Duration, byte Red, byte Green, byte Blue, bool ExtraEffects)
        {
            this.Id = Id;
            this.X = X;
            this.Y = Y;
            this.Remaining = Remaining;
            this.Duration = Duration;
            this.Red = Red;
            this.Green = Green;
            this.Blue = Blue;
            this.ExtraEffects = ExtraEffects;
        }
    }
[ChildOf(typeof(War3MinimapIconRegistry))]
    public sealed class MinimapIconRef : Entity, IAwake
    {
        public float X, Y;
        public byte Red, Green, Blue;
        public string TexturePath = "";
        public int FogState;
        public UnitLegacy UnitLegacy;
        public bool Visible = true, OrphanDestroy;
    }

    public readonly struct SpatialEventView
    {
        public readonly int EventId;
        public readonly bool FireOnEnter;
        public readonly int RegisteredUnitId;
        public readonly string RegisteredUnitType;
        public readonly Vec2 RegisteredUnitPosition;
        public readonly bool RegisteredUnitAlive;
        public readonly int InsideCount;
        public readonly long Transitions;
        public readonly long Accepted;

        public SpatialEventView(int EventId, bool FireOnEnter, int RegisteredUnitId, string RegisteredUnitType, Vec2 RegisteredUnitPosition, bool RegisteredUnitAlive, int InsideCount, long Transitions, long Accepted)
        {
            this.EventId = EventId;
            this.FireOnEnter = FireOnEnter;
            this.RegisteredUnitId = RegisteredUnitId;
            this.RegisteredUnitType = RegisteredUnitType;
            this.RegisteredUnitPosition = RegisteredUnitPosition;
            this.RegisteredUnitAlive = RegisteredUnitAlive;
            this.InsideCount = InsideCount;
            this.Transitions = Transitions;
            this.Accepted = Accepted;
        }
    }

    public readonly struct TimedTextView
    {
        public readonly int PlayerId;
        public readonly float X;
        public readonly float Y;
        public readonly float Remaining;
        public readonly string Text;

        public long MessageId { get; init; }

        public TimedTextView(int PlayerId, float X, float Y, float Remaining, string Text)
        {
            this.PlayerId = PlayerId;
            this.X = X;
            this.Y = Y;
            this.Remaining = Remaining;
            this.Text = Text;
        }
    }

    public readonly struct UbersplatView
    {
        public readonly long Id;
        public readonly float X;
        public readonly float Y;
        public readonly string Name;
        public readonly int Red;
        public readonly int Green;
        public readonly int Blue;
        public readonly int Alpha;
        public readonly bool ForcePaused;
        public readonly bool NoBirthTime;
        public readonly bool RenderAlways;
        public readonly bool Visible;

        public UbersplatView(long Id, float X, float Y, string Name, int Red, int Green, int Blue, int Alpha, bool ForcePaused, bool NoBirthTime, bool RenderAlways, bool Visible)
        {
            this.Id = Id;
            this.X = X;
            this.Y = Y;
            this.Name = Name;
            this.Red = Red;
            this.Green = Green;
            this.Blue = Blue;
            this.Alpha = Alpha;
            this.ForcePaused = ForcePaused;
            this.NoBirthTime = NoBirthTime;
            this.RenderAlways = RenderAlways;
            this.Visible = Visible;
        }
    }

    public readonly struct LightningView
    {
        public readonly long Id;
        public readonly string Name;
        public readonly float X1;
        public readonly float Y1;
        public readonly float Z1;
        public readonly float X2;
        public readonly float Y2;
        public readonly float Z2;
        public readonly float Red;
        public readonly float Green;
        public readonly float Blue;
        public readonly float Alpha;

        public LightningView(long Id, string Name, float X1, float Y1, float Z1, float X2, float Y2, float Z2, float Red, float Green, float Blue, float Alpha)
        {
            this.Id = Id;
            this.Name = Name;
            this.X1 = X1;
            this.Y1 = Y1;
            this.Z1 = Z1;
            this.X2 = X2;
            this.Y2 = Y2;
            this.Z2 = Z2;
            this.Red = Red;
            this.Green = Green;
            this.Blue = Blue;
            this.Alpha = Alpha;
        }
    }

    public readonly struct TerrainFogView
    {
        public readonly int Style;
        public readonly float Start;
        public readonly float End;
        public readonly float Density;
        public readonly float Red;
        public readonly float Green;
        public readonly float Blue;

        public TerrainFogView(int Style, float Start, float End, float Density, float Red, float Green, float Blue)
        {
            this.Style = Style;
            this.Start = Start;
            this.End = End;
            this.Density = Density;
            this.Red = Red;
            this.Green = Green;
            this.Blue = Blue;
        }
    }


[ChildOf(typeof(War3TextTagRegistry))]

    public sealed class TextTagRef : Entity, IAwake
    {
        public string Text = "";
        public float Size, X, Y, Z, VelocityX, VelocityY, Age, Lifespan, Fadepoint;
        public float AgeUpdated;
        public UnitLegacy UnitLegacy;
        public (int R, int G, int B, int A) Color = (255, 255, 255, 255);
        public bool Visible = true, Suspended, Permanent;
        public bool Removed;
    }

    [ChildOf(typeof(War3EnvironmentHandleRegistry))]
    public sealed class LightningRef : Entity, IAwake
    {
        public long Number;
        public string Name = "";
        public float X1, Y1, Z1, X2, Y2, Z2;
        public float Red = 1, Green = 1, Blue = 1, Alpha = 1;
        public bool Removed;
    }

    public readonly struct DialogButtonView
    {
        public readonly int Id;
        public readonly string Text;
        public readonly int Hotkey;
        public readonly bool IsQuit;

        public DialogButtonView(int Id, string Text, int Hotkey, bool IsQuit = false)
        {
            this.Id = Id;
            this.Text = Text;
            this.Hotkey = Hotkey;
            this.IsQuit = IsQuit;
        }
    }

    public readonly struct DialogView
    {
        public readonly int Id;
        public readonly string Message;
        public readonly IReadOnlyList<DialogButtonView> Buttons;

        public DialogView(int Id, string Message, IReadOnlyList<DialogButtonView> Buttons)
        {
            this.Id = Id;
            this.Message = Message;
            this.Buttons = Buttons;
        }
    }

    public readonly struct QuestItemView
    {
        public readonly string Description;
        public readonly bool Completed;

        public QuestItemView(string Description, bool Completed)
        {
            this.Description = Description;
            this.Completed = Completed;
        }
    }

    public readonly struct QuestView
    {
        public readonly string Title;
        public readonly string Description;
        public readonly string IconPath;
        public readonly bool Required;
        public readonly bool Completed;
        public readonly bool Discovered;
        public readonly bool Failed;
        public readonly bool Enabled;
        public readonly IReadOnlyList<QuestItemView> Items;
        public readonly object Identity;

        public QuestView(string Title, string Description, string IconPath,
            bool Required, bool Completed, bool Discovered, bool Failed, bool Enabled,
            IReadOnlyList<QuestItemView> Items, object Identity = null)
        {
            this.Title = Title;
            this.Description = Description;
            this.IconPath = IconPath;
            this.Required = Required;
            this.Completed = Completed;
            this.Discovered = Discovered;
            this.Failed = Failed;
            this.Enabled = Enabled;
            this.Items = Items;
            this.Identity = Identity;
        }
    }

    public readonly struct DefeatConditionView
    {
        public readonly string Description;

        public DefeatConditionView(string Description)
        {
            this.Description = Description;
        }
    }

    public readonly struct CinematicSceneView
    {
        public readonly int PortraitUnitId;
        public readonly int PlayerColor;
        public readonly string SpeakerTitle;
        public readonly string Text;
        public readonly float SceneDuration;
        public readonly float VoiceoverDuration;
        public readonly string PortraitIconPath;

        public CinematicSceneView(int PortraitUnitId, int PlayerColor, string SpeakerTitle,
            string Text, float SceneDuration, float VoiceoverDuration, string PortraitIconPath)
        {
            this.PortraitUnitId = PortraitUnitId;
            this.PlayerColor = PlayerColor;
            this.SpeakerTitle = SpeakerTitle;
            this.Text = Text;
            this.SceneDuration = SceneDuration;
            this.VoiceoverDuration = VoiceoverDuration;
            this.PortraitIconPath = PortraitIconPath;
        }
    }

    public readonly struct CineFilterView
    {
        public readonly bool Displayed;
        public readonly string Texture;
        public readonly float U0;
        public readonly float V0;
        public readonly float U1;
        public readonly float V1;
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;
        public readonly int BlendMode;

        public CineFilterView(bool Displayed, string Texture, float U0, float V0, float U1,
            float V1, float R, float G, float B, float A, int BlendMode)
        {
            this.Displayed = Displayed;
            this.Texture = Texture;
            this.U0 = U0;
            this.V0 = V0;
            this.U1 = U1;
            this.V1 = V1;
            this.R = R;
            this.G = G;
            this.B = B;
            this.A = A;
            this.BlendMode = BlendMode;
        }
    }
    [ChildOf(typeof(War3QuestRegistry))]
    public sealed class QuestRef : Entity, IAwake
    {
        public string Title = "", Description = "", IconPath = "";
        public object Identity;
        public QuestView? CachedView;
        public bool Required, Completed, Discovered, Failed;
        public bool Enabled = true;









    }


    [ChildOf(typeof(QuestRef))]
    public sealed class QuestItemRef : Entity, IAwake
    {
        public QuestRef Quest => Parent as QuestRef;
        public string Description = "";

        public bool Completed;
    }

    [ChildOf(typeof(War3QuestRegistry))]
    public sealed class DefeatConditionRef : Entity, IAwake

    {
        public string Description = "";
    }


    [ChildOf(typeof(War3EnvironmentHandleRegistry))]
    public sealed class UbersplatRef : Entity, IAwake
    {
        public long Number;
        public float X, Y;
        public string Name = "";

        public int Red, Green, Blue, Alpha;
        public bool ForcePaused, NoBirthTime, RenderAlways, Removed;
        public bool Visible = true;
    }


    [ChildOf(typeof(War3EnvironmentHandleRegistry))]
    public sealed class ImageRef : Entity, IAwake
    {
        public string File = "";
        public float SizeX, SizeY, SizeZ;
        public float X, Y, Z;
        public float OriginX, OriginY, OriginZ;
        public int ImageType;

        public bool Visible = true, Render, RenderAlways, ConstantHeight, AboveWater;
        public float ConstantHeightValue;
        public int Red = 255, Green = 255, Blue = 255, Alpha = 255;
        public bool Removed;
    }




    [ChildOf(typeof(War3EnvironmentHandleRegistry))]
    public sealed class CameraSetupRef : Entity, IAwake
    {
        public readonly Dictionary<int, float> Fields = new();
        public readonly Dictionary<int, float> FieldDurations = new();
        public float X, Y, PanDuration;
        public string Label = "";
    }


    [ChildOf(typeof(War3SoundRegistry))]
    public sealed class SoundRef : Entity, IAwake
    {
        public string Resource = "";
        public bool Looping;
        public bool Is3D;
        public UnitLegacy AttachedUnit;
        public System.Numerics.Vector3 Position;
        public float Volume = 127f;
        public float Pitch = 1f;
        public float MinDistance = 3000f;
        public float MaxDistance = 10000f;
        public float DistanceCutoff;
        public int Channel = 3;

        public int Duration;
        public float PlaybackSeconds;
        public uint Source;
        public bool Started;
        public bool Playing;
        public bool KillWhenDone;
        public bool EaxSetting;
        public int FadeInRate = 1;
        public int FadeOutRate = 1;
    }


    [ChildOf(typeof(War3ItemRegistry))]
    public sealed class ItemRef : Entity, IAwake
    {
        public int ItemId { get; internal set; }
        public int TypeId { get; internal set; }
        public string TypeCode { get; internal set; } = "";
        public Vec2 Position { get; set; }
        public bool Removed { get; set; }
        public bool IsIllusionCopy { get; set; }
        public int PlayerId { get; set; } = 15;
        public int Charges
        {
            get => NativeCharges;
            set
            {
                if (value <= 0) { NativeChargeFlags |= 0x1000; NativeCharges = 0; }
                else { NativeChargeFlags &= ~0x1000u; NativeCharges = value; }
            }
        }
        internal uint NativeChargeFlags;
        internal int NativeCharges;
        internal int CarrierFirst = -1, CarrierSecond = -1;
        public bool ChargesConsumed { get; set; }
        public UnitLegacy Owner { get; set; }
        public int Slot { get; set; } = -1;
        public bool Visible { get; set; } = true;
        public bool Invulnerable { get; set; }
        public bool Pawnable { get; set; }
        public bool Droppable { get; set; }
        public bool DropOnDeath { get; set; }
        public bool Powerup { get; set; }
        public float Life { get; set; } = 1f;
        public float MaxLife { get; set; } = 1f;
        public int Level { get; set; }
        public string Name { get; set; } = "";
        public int CooldownReadyTick { get; set; }
        public float CooldownTotal { get; set; }
        public int SpawnTick { get; set; }

        public War3TypeData RuntimeData;
        public ItemBonus Bonus;
        public readonly List<Ability> EquippedAbilities = new();
        public List<Ability> RuntimeAbilities;

    }
}