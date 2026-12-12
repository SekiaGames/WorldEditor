using System;
using System.Collections.Generic;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public event Action<string, object> EnvironmentChanged;

    List<EntityRef<War3TimedText>> TimedTexts => World?.TimedTextState?.Entries;
    long NextTimedTextId { get => World?.TimedTextState?.NextId ?? 0; set { if (World?.TimedTextState is { } state) state.NextId = value; } }

    Dictionary<int, Vec2> StartLocations => World?.ScriptEnvironmentState?.StartLocations;
    List<MinimapPing> MinimapPings => World?.ScriptEnvironmentState?.MinimapPings;
    long NextEnvironmentId { get => World?.ScriptEnvironmentState?.NextEnvironmentId ?? 0; set { if (World?.ScriptEnvironmentState is { } state) state.NextEnvironmentId = value; } }

    int CreepCampFilterState { get => World?.ScriptEnvironmentState?.CreepCampFilterState ?? 0; set { if (World?.ScriptEnvironmentState is { } state) state.CreepCampFilterState = value; } }
    int AllyColorFilterState { get => World?.ScriptEnvironmentState?.AllyColorFilterState ?? 0; set { if (World?.ScriptEnvironmentState is { } state) state.AllyColorFilterState = value; } }
    bool DoNotSaveReplayFlag { get => World?.ScriptEnvironmentState?.DoNotSaveReplay ?? false; set { if (World?.ScriptEnvironmentState is { } state) state.DoNotSaveReplay = value; } }

    public string ScriptMapName { get; private set; } = "";
    public string ScriptMapDescription { get; private set; } = "";
    public string DayNightModelsDay { get; private set; } = "";
    public string DayNightModelsNight { get; private set; } = "";
    public string SkyModel { get; private set; } = "";
    public string AmbientDaySound { get; private set; } = "";
    public string AmbientNightSound { get; private set; } = "";
    public (int R, int G, int B, int A) WaterBaseColor { get; private set; }
    public int ScriptPlayerCount { get; private set; }

    void NotifyEnvironment(string kind, object payload) => EnvironmentChanged?.Invoke(kind, payload);

    public TextTagRef CreateTextTag()
    {
        TextTagRef tag = War3TextTagOps.Create(World);
        NotifyEnvironment("texttag-create", tag);
        return tag;
    }

    public void DestroyTextTag(TextTagRef tag) => War3TextTagOps.Destroy(tag);

    public void SetTextTagText(TextTagRef tag, string text, float size)
    {
        if (tag == null) return;
        tag.Text = this.ResolveUiText(text);
        tag.Size = size;
        NotifyEnvironment("texttag", tag);
    }

    public void SetTextTagPos(TextTagRef tag, float x, float y, float height)
    {
        if (tag == null) return;
        tag.X = x;
        tag.Y = y;
        tag.Z = height;
        NotifyEnvironment("texttag", tag);
    }

    public void SetTextTagPosUnit(TextTagRef tag, UnitLegacy unit, float height)
    {
        if (tag == null || unit == null) return;
        tag.UnitLegacy = unit;
        tag.X = unit.Pos.X;
        tag.Y = unit.Pos.Y;
        tag.Z = height;
        NotifyEnvironment("texttag", tag);
    }

    public void SetTextTagColor(TextTagRef tag, int r, int g, int b, int a)
    {
        if (tag == null) return;
        tag.Color = JassFourCc.Rgba(r, g, b, a);
        NotifyEnvironment("texttag", tag);
    }

    public void SetTextTagVelocity(TextTagRef tag, float x, float y)
    {
        if (tag == null) return;
        tag.VelocityX = x;
        tag.VelocityY = y;
        NotifyEnvironment("texttag", tag);
    }

    public void SetTextTagVisibility(TextTagRef tag, bool visible)
    {
        if (tag != null) tag.Visible = visible;
    }

    public void SetTextTagSuspended(TextTagRef tag, bool suspended)
    {
        if (tag != null) tag.Suspended = suspended;
    }

    public void SetTextTagPermanent(TextTagRef tag, bool permanent)
    {
        if (tag != null) tag.Permanent = permanent;
    }

    public void SetTextTagAge(TextTagRef tag, float age)
    {
        if (tag != null) tag.Age = age;
    }

    public void SetTextTagLifespan(TextTagRef tag, float lifespan)
    {
        if (tag != null) tag.Lifespan = lifespan;
    }

    public void SetTextTagFadepoint(TextTagRef tag, float fadepoint)
    {
        if (tag != null) tag.Fadepoint = fadepoint;
    }

    public LightningRef AddLightning(string name, bool checkVisibility, float x1, float y1,
        float x2, float y2) =>
        AddLightningEx(name, checkVisibility, x1, y1, TerrainHeight(x1, y1),
            x2, y2, TerrainHeight(x2, y2));

    public LightningRef AddLightningEx(string name, bool checkVisibility, float x1, float y1,
        float z1, float x2, float y2, float z2)
    {
        LightningRef lightning = War3EnvironmentHandleOps.Create<LightningRef>(World);
        lightning.Number = ++NextEnvironmentId;
        lightning.Name = name ?? "";
        lightning.X1 = x1;
        lightning.Y1 = y1;
        lightning.Z1 = z1;
        lightning.X2 = x2;
        lightning.Y2 = y2;
        lightning.Z2 = z2;
        NotifyEnvironment("lightning", lightning);
        return lightning;
    }

    public bool MoveLightning(LightningRef lightning, bool checkVisibility, float x1, float y1,
        float x2, float y2) =>
        MoveLightningEx(lightning, checkVisibility, x1, y1, TerrainHeight(x1, y1),
            x2, y2, TerrainHeight(x2, y2));

    public bool MoveLightningEx(LightningRef lightning, bool checkVisibility, float x1, float y1,
        float z1, float x2, float y2, float z2)
    {
        if (lightning == null || lightning.Removed) return false;
        lightning.X1 = x1;
        lightning.Y1 = y1;
        lightning.Z1 = z1;
        lightning.X2 = x2;
        lightning.Y2 = y2;
        lightning.Z2 = z2;
        NotifyEnvironment("lightning", lightning);
        return true;
    }

    public bool SetLightningColor(LightningRef lightning, float r, float g, float b, float a)
    {
        if (lightning == null) return false;
        lightning.Red = Math.Clamp(r, 0f, 1f);
        lightning.Green = Math.Clamp(g, 0f, 1f);
        lightning.Blue = Math.Clamp(b, 0f, 1f);
        lightning.Alpha = Math.Clamp(a, 0f, 1f);
        NotifyEnvironment("lightning", lightning);
        return true;
    }

    public float GetLightningColorR(LightningRef lightning) => lightning?.Red ?? 0f;
    public float GetLightningColorG(LightningRef lightning) => lightning?.Green ?? 0f;
    public float GetLightningColorB(LightningRef lightning) => lightning?.Blue ?? 0f;
    public float GetLightningColorA(LightningRef lightning) => lightning?.Alpha ?? 0f;

    public bool DestroyLightning(LightningRef lightning)
    {
        if (lightning == null) return false;
        lightning.Removed = true;
        War3EnvironmentHandleOps.Destroy(lightning);
        return true;
    }

    public QuestRef CreateQuest()
    {
        QuestRef quest = War3QuestOps.Create<QuestRef>(World);
        NotifyEnvironment("quest", quest);
        return quest;
    }

    public void DestroyQuest(QuestRef quest) => War3QuestOps.Destroy(quest);
    public void QuestSetTitle(QuestRef quest, string title) { if (quest != null) { quest.Title = this.ResolveUiText(title); NotifyEnvironment("quest", quest); } }
    public void QuestSetDescription(QuestRef quest, string description) { if (quest != null) { quest.Description = this.ResolveUiText(description); NotifyEnvironment("quest", quest); } }
    public void QuestSetIconPath(QuestRef quest, string path) { if (quest != null) quest.IconPath = path ?? ""; }
    public void QuestSetRequired(QuestRef quest, bool required) { if (quest != null) quest.Required = required; }
    public void QuestSetCompleted(QuestRef quest, bool completed) { if (quest != null) { quest.Completed = completed; NotifyEnvironment("quest", quest); } }
    public void QuestSetDiscovered(QuestRef quest, bool discovered) { if (quest != null) { quest.Discovered = discovered; NotifyEnvironment("quest", quest); } }
    public void QuestSetEnabled(QuestRef quest, bool enabled) { if (quest != null) { quest.Enabled = enabled; NotifyEnvironment("quest", quest); } }
    public bool IsQuestRequired(QuestRef quest) => quest?.Required == true;
    public bool IsQuestCompleted(QuestRef quest) => quest?.Completed == true;
    public bool IsQuestDiscovered(QuestRef quest) => quest?.Discovered == true;
    public bool IsQuestFailed(QuestRef quest) => quest?.Failed == true;
    public bool IsQuestEnabled(QuestRef quest) => quest?.Enabled == true;

    public QuestItemRef QuestCreateItem(QuestRef quest)
    {
        if (quest == null) return null;
        QuestItemRef item = quest.AddChild<QuestItemRef>();
        NotifyEnvironment("quest", quest);
        return item;
    }

    public void QuestItemSetDescription(QuestItemRef item, string description)
    {
        if (item != null) item.Description = this.ResolveUiText(description);
    }

    public void QuestItemSetCompleted(QuestItemRef item, bool completed)
    {
        if (item == null) return;
        item.Completed = completed;
        NotifyEnvironment("quest", item.Quest);
    }

    public bool IsQuestItemCompleted(QuestItemRef item) => item?.Completed == true;
    public void FlashQuestDialogButton() => NotifyEnvironment("quest-flash", null);
    public void ForceQuestDialogUpdate() => NotifyEnvironment("quest-update", null);

    public DefeatConditionRef CreateDefeatCondition() =>
        War3QuestOps.Create<DefeatConditionRef>(World);

    public void DestroyDefeatCondition(DefeatConditionRef condition) =>
        War3QuestOps.Destroy(condition);

    public void DefeatConditionSetDescription(DefeatConditionRef condition, string text)
    {
        if (condition != null) condition.Description = this.ResolveUiText(text);
    }

    public void QuestMessage(int playerId, string title, string text) =>
        NotifyEnvironment("quest-message", (playerId, this.ResolveUiText(title), this.ResolveUiText(text)));

    QuestView[] _questViews = Array.Empty<QuestView>();

    public IReadOnlyList<QuestView> GetQuestViews()
    {
        List<QuestRef> quests = War3QuestOps.All<QuestRef>(World);
        QuestView[] next = _questViews.Length == quests.Count ? null : new QuestView[quests.Count];
        for (int index = 0; index < quests.Count; index++)
        {
            QuestView view = GetQuestView(quests[index]);
            if (next != null) next[index] = view;
            else if (!ReferenceEquals(view, _questViews[index]))
            {
                next = (QuestView[])_questViews.Clone();
                next[index] = view;
            }
        }
        if (next != null) _questViews = next;
        return _questViews;
    }

    QuestView GetQuestView(QuestRef quest)
    {
        QuestView? cachedView = quest.CachedView;
        string title = this.ResolveUiText(quest.Title), description = this.ResolveUiText(quest.Description);
        List<QuestItemRef> questItems = quest.Children.Values.OfType<QuestItemRef>().OrderBy(item => item.Id).ToList();
        QuestItemView[] items = new QuestItemView[questItems.Count];
        for (int index = 0; index < questItems.Count; index++)
            items[index] = new QuestItemView(this.ResolveUiText(questItems[index].Description), questItems[index].Completed);
        if (cachedView is { } cached && cached.Title == title && cached.Description == description
            && cached.IconPath == quest.IconPath && cached.Required == quest.Required
            && cached.Completed == quest.Completed && cached.Discovered == quest.Discovered
            && cached.Failed == quest.Failed && cached.Enabled == quest.Enabled
            && cached.Items.Count == items.Length && cached.Items.SequenceEqual(items))
            return cached;
        QuestView view = new QuestView(title, description, quest.IconPath,
            quest.Required, quest.Completed, quest.Discovered, quest.Failed, quest.Enabled,
            items, quest.Identity);
        quest.CachedView = view;
        return view;
    }

    public IReadOnlyList<DefeatConditionView> GetDefeatConditionViews()
    {
        List<DefeatConditionRef> conditions = War3QuestOps.All<DefeatConditionRef>(World);
        var views = new List<DefeatConditionView>(conditions.Count);
        foreach (DefeatConditionRef condition in conditions)
            views.Add(new DefeatConditionView(this.ResolveUiText(condition.Description)));
        return views;
    }

    public DialogView? GetVisibleDialog(int playerId) => this.GetVisibleDialogView(playerId);

    CinematicSceneView? _cinematicScene;
    float _cinematicSceneRemaining;

    public CinematicSceneView? CinematicScene => _cinematicScene;

    EntityRef<War3CineFilter> _cineFilter;

    War3CineFilter CineFilterEntity()
    {
        if (_cineFilter.Entity != null) return _cineFilter.Entity;
        Scene scene = World?.Scene;
        if (scene == null) return null;
        War3CineFilter filter = scene.AddChild<War3CineFilter>();
        _cineFilter = filter;
        return filter;
    }
    [StaticField]
    static readonly CineFilterView HiddenCineFilter =
        new(false, null, 0f, 0f, 1f, 1f, 0f, 0f, 0f, 0f, 0);

    public CineFilterView GetCineFilter()
    {
        War3CineFilter f = _cineFilter.Entity;
        if (f == null || !f.Displayed) return HiddenCineFilter;
        float t = f.Duration > 0f
            ? Math.Clamp(f.Elapsed / f.Duration, 0f, 1f) : 1f;
        return new CineFilterView(true, f.Texture,
            Lerp(f.StartU0, f.EndU0, t),
            Lerp(f.StartV0, f.EndV0, t),
            Lerp(f.StartU1, f.EndU1, t),
            Lerp(f.StartV1, f.EndV1, t),
            Lerp(f.StartR, f.EndR, t),
            Lerp(f.StartG, f.EndG, t),
            Lerp(f.StartB, f.EndB, t),
            Lerp(f.StartA, f.EndA, t),
            f.BlendMode);
    }

    static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public void SetCineFilterTexture(string texture)
    {
        War3CineFilter f = CineFilterEntity();
        if (f != null) f.Texture = texture ?? "";
    }

    public void SetCineFilterBlendMode(int mode)
    {
        War3CineFilter f = CineFilterEntity();
        if (f != null) f.BlendMode = mode;
    }

    public void SetCineFilterTexMapFlags(int flags)
    {
        War3CineFilter f = CineFilterEntity();
        if (f != null) f.TexMapFlags = flags;
    }

    public void SetCineFilterStartUV(float u0, float v0, float u1, float v1)
    {
        War3CineFilter f = CineFilterEntity();
        if (f == null) return;
        f.StartU0 = u0; f.StartV0 = v0; f.StartU1 = u1; f.StartV1 = v1;
    }

    public void SetCineFilterEndUV(float u0, float v0, float u1, float v1)
    {
        War3CineFilter f = CineFilterEntity();
        if (f == null) return;
        f.EndU0 = u0; f.EndV0 = v0; f.EndU1 = u1; f.EndV1 = v1;
    }

    public void SetCineFilterStartColor(byte red, byte green, byte blue, byte alpha)
    {
        War3CineFilter f = CineFilterEntity();
        if (f == null) return;
        f.StartR = red / 255f; f.StartG = green / 255f; f.StartB = blue / 255f; f.StartA = alpha / 255f;
    }

    public void SetCineFilterEndColor(byte red, byte green, byte blue, byte alpha)
    {
        War3CineFilter f = CineFilterEntity();
        if (f == null) return;
        f.EndR = red / 255f; f.EndG = green / 255f; f.EndB = blue / 255f; f.EndA = alpha / 255f;
    }

    public void SetCineFilterDuration(float duration)
    {
        War3CineFilter f = CineFilterEntity();
        if (f != null) f.Duration = Math.Max(0f, duration);
    }

    public void DisplayCineFilter(bool display)
    {
        War3CineFilter f = CineFilterEntity();
        if (f == null) return;
        f.Displayed = display;
        f.Elapsed = 0f;
    }

    void AdvanceCineFilter(float delta)
    {
        War3CineFilter f = _cineFilter.Entity;
        if (f != null && f.Displayed && f.Duration > 0f && f.Elapsed < f.Duration)
            f.Elapsed = Math.Min(f.Duration, f.Elapsed + delta);
    }

    public void RequestEndCinematic(int playerId)
    {
        EventBus.Fire(World, new EventContext
        {
            Event = GameEvent.PlayerEndCinematic,
            TriggerPlayerId = playerId,
        });
    }

    internal void StepCinematicScene(float delta)
    {
        if (_cinematicScene == null || delta <= 0f) return;
        _cinematicSceneRemaining -= delta;
        if (_cinematicSceneRemaining > 0f) return;
        _cinematicScene = null;
        _cinematicSceneRemaining = 0f;
    }

    public void PingMinimap(float x, float y, float duration) =>
        PingMinimapEx(x, y, duration, 255, 255, 255, true);

    public void PingMinimapEx(float x, float y, float duration, int red, int green, int blue,
        bool extra)
    {
        int id = (int)++NextEnvironmentId;
        MinimapPings.Add(new MinimapPing(id, new Vec2(x, y), World?.Now ?? 0f,
            MathF.Max(0f, duration), (byte)Math.Clamp(red, 0, 255),
            (byte)Math.Clamp(green, 0, 255), (byte)Math.Clamp(blue, 0, 255), extra));
        NotifyEnvironment("minimap-ping", (x, y, duration, red, green, blue));
    }

    public void PingMinimapForLocalPlayer(float x, float y) =>
        PingMinimapEx(x, y, 1.5f, 0, 255, 0, true);

    public int CreateMinimapIcon(float x, float y, int red, int green, int blue,
        string pingPath, int fogState, int userData)
    {
        int id = (int)++NextEnvironmentId;
        MinimapIconRef icon = War3MinimapIconOps.Create(World, id);
        icon.X = x;
        icon.Y = y;
        icon.Red = (byte)Math.Clamp(red, 0, 255);
        icon.Green = (byte)Math.Clamp(green, 0, 255);
        icon.Blue = (byte)Math.Clamp(blue, 0, 255);
        icon.TexturePath = pingPath ?? "";
        icon.FogState = fogState;
        NotifyEnvironment("minimap-icon", id);
        return id;
    }

    public int CreateMinimapIconAtLoc(Vec2 location, int red, int green, int blue,
        string pingPath, int fogState, int userData) =>
        CreateMinimapIcon(location.X, location.Y, red, green, blue, pingPath, fogState, userData);

    public int CreateMinimapIconOnUnit(UnitLegacy unit, int red, int green, int blue,
        string pingPath, int fogState, int userData)
    {
        if (unit == null) return -1;
        int id = (int)++NextEnvironmentId;
        MinimapIconRef icon = War3MinimapIconOps.Create(World, id);
        icon.X = unit.Pos.X;
        icon.Y = unit.Pos.Y;
        icon.UnitLegacy = unit;
        icon.Red = (byte)Math.Clamp(red, 0, 255);
        icon.Green = (byte)Math.Clamp(green, 0, 255);
        icon.Blue = (byte)Math.Clamp(blue, 0, 255);
        icon.TexturePath = pingPath ?? "";
        icon.FogState = fogState;
        NotifyEnvironment("minimap-icon", id);
        return id;
    }

    public void DestroyMinimapIcon(int id) => War3MinimapIconOps.Destroy(World, id);

    public void SetMinimapIconVisible(int id, bool visible)
    {
        MinimapIconRef icon = War3MinimapIconOps.Get(World, id);
        if (icon != null) icon.Visible = visible;
    }

    public IReadOnlyList<MinimapIconView> GetMinimapIcons()
    {
        List<MinimapIconRef> icons = War3MinimapIconOps.All(World);
        var views = new List<MinimapIconView>(icons.Count);
        foreach (MinimapIconRef icon in icons)
        {
            if (icon == null || !icon.Visible) continue;
            float x = icon.UnitLegacy?.Pos.X ?? icon.X;
            float y = icon.UnitLegacy?.Pos.Y ?? icon.Y;
            views.Add(new MinimapIconView(x, y, icon.Red, icon.Green, icon.Blue,
                icon.TexturePath, icon.FogState));
        }
        return views;
    }

    public IReadOnlyList<MinimapPingView> GetMinimapPings()
    {
        float now = World?.Now ?? 0f;
        var views = new List<MinimapPingView>(MinimapPings.Count);
        for (int index = MinimapPings.Count - 1; index >= 0; index--)
        {
            MinimapPing ping = MinimapPings[index];
            float remaining = ping.CreatedAt + ping.Duration - now;
            if (remaining <= 0f)
            {
                MinimapPings.RemoveAt(index);
                continue;
            }
            views.Add(new MinimapPingView(ping.Id, ping.Position.X, ping.Position.Y, remaining,
                ping.Duration, ping.Red, ping.Green, ping.Blue, ping.Extra));
        }
        return views;
    }

    public IReadOnlyList<TextTagRef> GetTextTags() => War3TextTagOps.Collect(World);

    public IReadOnlyList<LightningView> GetLightnings()
    {
        List<LightningRef> lightnings = War3EnvironmentHandleOps.All<LightningRef>(World);
        var views = new List<LightningView>(lightnings.Count);
        foreach (LightningRef lightning in lightnings)
        {
            if (lightning == null || lightning.Removed) continue;
            views.Add(new LightningView(lightning.Number, lightning.Name,
                lightning.X1, lightning.Y1, lightning.Z1, lightning.X2, lightning.Y2, lightning.Z2,
                lightning.Red, lightning.Green, lightning.Blue, lightning.Alpha));
        }
        return views;
    }

    public IReadOnlyList<UbersplatView> GetUbersplats() => GetUbersplatViews();

    public IReadOnlyList<UbersplatView> GetUbersplatViews()
    {
        List<UbersplatRef> splats = War3EnvironmentHandleOps.All<UbersplatRef>(World);
        var views = new List<UbersplatView>(splats.Count);
        foreach (UbersplatRef splat in splats)
        {
            if (splat == null || splat.Removed) continue;
            views.Add(new UbersplatView(splat.Number, splat.X, splat.Y, splat.Name,
                splat.Red, splat.Green, splat.Blue, splat.Alpha,
                splat.ForcePaused, splat.NoBirthTime, splat.RenderAlways, splat.Visible));
        }
        return views;
    }

    public IReadOnlyList<SpatialEventView> GetSpatialEventDiagnostics() =>
        Array.Empty<SpatialEventView>();

    public void SetMinimapIconOrphanDestroy(int id, bool destroy) { }
    public void SetAltMinimapIcon(string path) => NotifyEnvironment("minimap-alt-icon", path);
    public int GetCreepCampFilterState() => CreepCampFilterState;
    public void SetCreepCampFilterState(int state) => CreepCampFilterState = state;
    public void EnableMinimapFilterButtons(bool enableAlly, bool enableCreep) { }

    public void VolumeGroupSetVolume(int channel, float volume, float fadeSeconds = 0f) =>
        AudioScene.SetWar3ChannelVolume(channel, Math.Clamp(volume, 0f, 1f), fadeSeconds);

    public void VolumeGroupReset(int channel) =>
        AudioScene.SetWar3ChannelVolume(channel, 1f, 1f);

    public void SetCinematicScene(string portraitModel, int red, int green, int blue,
        string title, string text, float duration)
    {
        _cinematicScene = new CinematicSceneView(0, 0, this.ResolveUiText(title),
            this.ResolveUiText(text), duration, duration, portraitModel ?? "");
        _cinematicSceneRemaining = duration;
        NotifyEnvironment("cinematic-scene",
            (portraitModel, JassFourCc.Rgba(red, green, blue, 255), this.ResolveUiText(title),
                this.ResolveUiText(text), duration));
    }

    public void EndCinematicScene()
    {
        _cinematicScene = null;
        _cinematicSceneRemaining = 0f;
        NotifyEnvironment("cinematic-end", null);
    }

    public void PlayCinematic(string name) => NotifyEnvironment("cinematic", name);
    public void PlayModelCinematic(string name) => NotifyEnvironment("cinematic", name);

    public void DefineStartLocation(int index, float x, float y) =>
        StartLocations[index] = new Vec2(x, y);

    public void DefineStartLocationLoc(int index, Vec2 location) =>
        StartLocations[index] = location;

    public Vec2 GetStartLocationLoc(int index) =>
        StartLocations.TryGetValue(index, out Vec2 location) ? location : default;

    public float GetStartLocationX(int index) => GetStartLocationLoc(index).X;
    public float GetStartLocationY(int index) => GetStartLocationLoc(index).Y;

    public void SetPlayerStartLocation(int playerId, int index) =>
        Player(playerId).StartLocation = index;

    public void SetPlayerStartLocationLoc(int playerId, Vec2 location)
    {
        int index = Player(playerId).StartLocation;
        if (index < 0) index = playerId;
        StartLocations[index] = location;
        Player(playerId).StartLocation = index;
    }

    public float GetPlayerStartLocationX(int playerId)
    {
        PlayerState player = Player(playerId);
        int index = player.StartLocation >= 0 ? player.StartLocation : playerId;
        return GetStartLocationLoc(index).X;
    }

    public float GetPlayerStartLocationY(int playerId)
    {
        PlayerState player = Player(playerId);
        int index = player.StartLocation >= 0 ? player.StartLocation : playerId;
        return GetStartLocationLoc(index).Y;
    }

    public void DisplayTimedTextToPlayer(int playerId, float x, float y, float duration,
        string message)
    {
        string text = this.ResolveUiText(message);
        Scene scene = World?.Scene;
        if (scene == null) return;
        War3TimedText timedText = scene.AddChild<War3TimedText>();
        timedText.Id = ++NextTimedTextId;
        timedText.PlayerId = playerId;
        timedText.X = x;
        timedText.Y = y;
        timedText.EndAt = (World?.Now ?? 0f) + MathF.Max(0f, duration);
        timedText.Text = text;
        TimedTexts.Add(timedText);
        NotifyEnvironment("timed-text", (playerId, x, y, duration, text));
    }

    public IReadOnlyList<TimedTextView> GetTimedTexts(int playerId)
    {
        float now = World?.Now ?? 0f;
        var views = new List<TimedTextView>();
        for (int index = TimedTexts.Count - 1; index >= 0; index--)
        {
            War3TimedText entry = TimedTexts[index].Entity;
            if (entry == null) { TimedTexts.RemoveAt(index); continue; }
            float remaining = entry.EndAt - now;
            if (remaining <= 0f)
            {
                TimedTexts.RemoveAt(index);
                entry.Dispose();
                continue;
            }
            if (entry.PlayerId != playerId) continue;
            views.Add(new TimedTextView(entry.PlayerId, entry.X, entry.Y, remaining, entry.Text)
            {
                MessageId = entry.Id,
            });
        }
        return views;
    }

    public void ClearTextMessages()
    {
        TimedTexts.Clear();
        NotifyEnvironment("clear-text", null);
    }

    public void DoNotSaveReplay() => DoNotSaveReplayFlag = true;

    public int GetAllyColorFilterState() => AllyColorFilterState;
    public void SetAllyColorFilterState(int state) => AllyColorFilterState = state;
    public void ClearSelection() => NotifyEnvironment("clear-selection", null);

    public void SelectUnit(UnitLegacy unit, bool selected) =>
        NotifyEnvironment("select-unit", (unit, selected));

    public void SetDayNightModels(string day, string night)
    {
        DayNightModelsDay = day ?? "";
        DayNightModelsNight = night ?? "";
        NotifyEnvironment("daynight-models", (DayNightModelsDay, DayNightModelsNight));
    }

    public void SetSkyModel(string path)
    {
        SkyModel = path ?? "";
        NotifyEnvironment("sky-model", SkyModel);
    }

    public void SetAmbientDaySound(string label)
    {
        AmbientDaySound = label ?? "";
        NotifyEnvironment("ambient-day", AmbientDaySound);
    }

    public void SetAmbientNightSound(string label)
    {
        AmbientNightSound = label ?? "";
        NotifyEnvironment("ambient-night", AmbientNightSound);
    }

    public void SetWaterBaseColor(int r, int g, int b, int a)
    {
        WaterBaseColor = JassFourCc.Rgba(r, g, b, a);
        NotifyEnvironment("water-color", WaterBaseColor);
    }

    public void SetPlayers(int count) => ScriptPlayerCount = Math.Max(0, count);

    public void SetMapName(string name)
    {
        ScriptMapName = this.ResolveUiText(name);
        NotifyEnvironment("map-name", ScriptMapName);
    }

    public void SetMapDescription(string description)
    {
        ScriptMapDescription = this.ResolveUiText(description);
        NotifyEnvironment("map-description", ScriptMapDescription);
    }

    public float GetCameraMargin(int side)
    {
        if (CameraScene == null) return 0f;
        var margins = CameraScene.War3CameraMargins();
        return side switch
        {
            0 => margins.X,
            1 => margins.Y,
            2 => margins.Z,
            3 => margins.W,
            _ => 0f,
        };
    }

    public float GetCameraBoundMinX() => CameraScene.War3CameraBounds().X;
    public float GetCameraBoundMinY() => CameraScene.War3CameraBounds().Y;
    public float GetCameraBoundMaxX() => CameraScene.War3CameraBounds().Z;
    public float GetCameraBoundMaxY() => CameraScene.War3CameraBounds().W;

    public void TerrainDeformRipple(float x, float y, float radius, float depth,
        int duration, float variation, float frequency) =>
        NotifyEnvironment("terrain-ripple", (x, y, radius, depth, duration, variation, frequency));

    public UbersplatRef CreateUbersplat(float x, float y, string name, int red, int green,
        int blue, int alpha, bool forcePaused, bool noBirthTime)
    {
        UbersplatRef splat = War3EnvironmentHandleOps.Create<UbersplatRef>(World);
        splat.Number = ++NextEnvironmentId;
        splat.X = x;
        splat.Y = y;
        splat.Name = name ?? "";
        splat.Red = red;
        splat.Green = green;
        splat.Blue = blue;
        splat.Alpha = alpha;
        splat.ForcePaused = forcePaused;
        splat.NoBirthTime = noBirthTime;
        NotifyEnvironment("ubersplat", splat);
        return splat;
    }

    public void DestroyUbersplat(UbersplatRef splat)
    {
        if (splat == null) return;
        splat.Removed = true;
        War3EnvironmentHandleOps.Destroy(splat);
    }

    public void SetUbersplatRenderAlways(UbersplatRef splat, bool renderAlways)
    {
        if (splat != null) splat.RenderAlways = renderAlways;
    }

    public ImageRef CreateImage(string file, float sizeX, float sizeY, float sizeZ,
        float posX, float posY, float posZ, float originX, float originY, float originZ,
        int imageType)
    {
        ImageRef image = War3EnvironmentHandleOps.Create<ImageRef>(World);
        image.File = file ?? "";
        image.SizeX = sizeX;
        image.SizeY = sizeY;
        image.SizeZ = sizeZ;
        image.X = posX;
        image.Y = posY;
        image.Z = posZ;
        image.OriginX = originX;
        image.OriginY = originY;
        image.OriginZ = originZ;
        image.ImageType = imageType;
        NotifyEnvironment("image", image);
        return image;
    }

    public void DestroyImage(ImageRef image) { if (image != null) { image.Removed = true; War3EnvironmentHandleOps.Destroy(image); } }
    public void ShowImage(ImageRef image, bool visible) { if (image != null) image.Visible = visible; }
    public void SetImagePosition(ImageRef image, float x, float y, float z) { if (image != null) { image.X = x; image.Y = y; image.Z = z; NotifyEnvironment("image", image); } }
    public void SetImageColor(ImageRef image, int r, int g, int b, int a) { if (image == null) return; var c = JassFourCc.Rgba(r, g, b, a); image.Red = c.R; image.Green = c.G; image.Blue = c.B; image.Alpha = c.A; NotifyEnvironment("image", image); }
    public void SetImageRender(ImageRef image, bool render) { if (image != null) image.Render = render; }
    public void SetImageRenderAlways(ImageRef image, bool renderAlways) { if (image != null) image.RenderAlways = renderAlways; }
    public void SetImageConstantHeight(ImageRef image, bool flag, float height) { if (image == null) return; image.ConstantHeight = flag; image.ConstantHeightValue = height; }
    public void SetImageAboveWater(ImageRef image, bool aboveWater, bool useWaterHeight) { if (image != null) image.AboveWater = aboveWater; }
    public void SetImageType(ImageRef image, int type) { if (image != null) image.ImageType = type; }

    float TerrainHeight(float x, float y) => World?.Terrain?.GetHeight(x, y) ?? 0f;
}