using UnitFactory = ET.WorldEditor.Game.Legacy.UnitFactory;
using ET.WorldEditor.Game.Legacy;
using DefenseType = ET.OpenWC3.DefenseType;
using AttackType = ET.OpenWC3.AttackType;
using MeleeRules = ET.OpenWC3.Game.MeleeRules;
using UiCommandKind = ET.Fdf.UiCommandKind;
using UiNativeCommandBinding = ET.Fdf.UiNativeCommandBinding;
using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;

using ET.WorldEditor.Game.UI;
using ET.Fdf;
using ET.Client;
using ET.WorldEditor.Game.UI;
using NVector4 = System.Numerics.Vector4;
namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    private void RefreshConstruction()
    {
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (unit.Alive && unit.IsUnderConstruction)
            {
                float progress = unit.BuildTotal <= 0f ? 1f : 1f - unit.BuildRemaining / unit.BuildTotal;
                unit.View.SetBuildProgress(progress);
                State.Visual.Presentation.Entity.ConstructingUnits.Add(unit.SimulationId);
                continue;
            }
            if (State.Visual.Presentation.Entity.ConstructingUnits.Remove(unit.SimulationId))
                unit.View.Play("Stand", restart: true);
        }
    }

    internal ET.War3AbilityStateInfo? EtAbilityOf(Unit unit, string rawcode)
    {
        if (unit == null || string.IsNullOrEmpty(rawcode)) return null;
        IReadOnlyList<ET.War3AbilityStateInfo> abilities = unit.AcquiredAbilities;
        if (abilities == null) return null;
        foreach (ET.War3AbilityStateInfo ability in abilities)
            if (string.Equals(ability.Rawcode, rawcode, StringComparison.OrdinalIgnoreCase)) return ability;
        return null;
    }

    private string AbilityText(Unit hero)
    {
        IReadOnlyList<ET.War3AbilityStateInfo> abilities = hero.AcquiredAbilities;
        if (abilities != null)
        {
            var mirrored = new List<string>();
            foreach (ET.War3AbilityStateInfo ability in abilities)
                mirrored.Add(ability.Level > 0 ? $"{ability.Name}{ability.Level}" : $"{ability.Name}(未学)");
            return mirrored.Count == 0 ? "-" : string.Join("、", mirrored);
        }
        return "-";
    }

    private string InventoryText(Unit hero)
    {
        if (hero.Inventory.ItemCount == 0) return "空";
        var names = new List<string>();
        for (int slot = 0; slot < Unit.InventorySize; slot++)
        {
            Item item = hero.Inventory[slot];
            if (item != null) names.Add(item.Type.Value.Name);
        }
        return $"{hero.Inventory.ItemCount}/{Unit.InventorySize} " + string.Join("、", names);
    }

    private string RallyText(Unit building)
    {
        Unit rallyUnit = RallyUnitTarget(building);
        if (rallyUnit != null)
        {
            if (rallyUnit.Gold > 0) return $"采金 {rallyUnit.Type.Name}";
            return AreAllied(rallyUnit.Player, building.Player)
                ? $"跟随 {rallyUnit.Type.Name}"
                : $"攻击 {rallyUnit.Type.Name}";
        }
        TreeState rallyTree = RallyTreeOf(building);
        if (rallyTree != null) return TreeAlive(rallyTree) ? "伐木" : "伐木（已倒）";
        if (RallyWorldPoint(building) is { } rallyPoint) return $"({rallyPoint.X:0}, {rallyPoint.Z:0})";
        return "未设";
    }

    private string DescribeUnit(Unit unit)
    {
        if (unit.IsUnderConstruction) return $"剩余 {Mathf.Max(0f, unit.BuildRemaining):0.0}s";

        if (unit.IsHero)
        {
            float bonusDamage = DisplayDamageBonus(unit);
            int next = GameplayConfig().XpToNext(unit.SimLevel);
            return $"等级 {unit.SimLevel}   力量 {unit.Strength}  敏捷 {unit.Agility}  智力 {unit.Intelligence}"
                + $"   攻击 {unit.Type.MinDamage + bonusDamage:0}-{unit.Type.MaxDamage + bonusDamage:0}（{AttackLabel(unit.Type.AttackType)}）"
                + $"   法力 {unit.Mana:0}/{unit.MaxMana:0}   (主属性 {unit.Type.Primary})"
                + (unit.SimLevel >= GameplayConfig().MaxHeroLevel ? "   经验 满级" : $"   经验 {unit.Xp:0}/{next}  技能点 {unit.SkillPoints}")
                + $"   物品 {InventoryText(unit)}"
                + $"\n技能 {AbilityText(unit)}";
        }

        float bonus = DisplayDamageBonus(unit);
        float armor = DisplayArmorOf(unit);
        float reduction = (1f - GameplayConfig().ArmorFactor(armor)) * 100f;
        if (unit.Type.CanAttack)
        {
            return $"攻击 {unit.Type.MinDamage + bonus:0}-{unit.Type.MaxDamage + bonus:0}（{AttackLabel(unit.Type.AttackType)}）"
                + $"    护甲 {armor:0.0}（{DefenseLabel(unit.Type.DefenseType)} 减伤{reduction:0}%）"
                + $"    射程 {unit.Type.AttackRange:0}";
        }
        return $"护甲 {armor:0.0}（{DefenseLabel(unit.Type.DefenseType)} 减伤{reduction:0}%）"
            + $"    速度 {unit.Type.Speed:0}    供给 {unit.Type.FoodMade}";
    }

    private static bool IsNeutralShop(Unit unit)
    {
        if (unit == null || !unit.IsBuilding || unit.Type == null) return false;
        if (unit.Player != MeleeRules.PlayerNeutralPassive && unit.Player != MeleeRules.PlayerNeutralHostile) return false;
        return unit.Type.IsShop || unit.Type.SellsUnits;
    }

    private static string AttackLabel(AttackType attack) => attack switch
    {
        AttackType.Normal => "普通",
        AttackType.Pierce => "穿刺",
        AttackType.Siege => "攻城",
        AttackType.Magic => "魔法",
        AttackType.Chaos => "混乱",
        AttackType.Hero => "英雄",
        _ => "无",
    };

    private static string DefenseLabel(DefenseType defense) => defense switch
    {
        DefenseType.Small => "轻甲",
        DefenseType.Medium => "中甲",
        DefenseType.Large => "重甲",
        DefenseType.Fort => "加固",
        DefenseType.Unarmored => "无甲",
        DefenseType.Hero => "英雄",
        DefenseType.Divine => "神圣",
        _ => "无",
    };

    private Texture2D LoadMinimapBaseTexture(MapSource map)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(map.Info?.MinimapTgaPath))
            candidates.Add(map.Info.Value.MinimapTgaPath);
        candidates.Add("war3mapMap.tga");
        candidates.Add("war3mapMap.blp");
        candidates.Add("war3mapMap.png");
        candidates.Add("minimap.tga");

        foreach (string candidate in candidates)
        {
            string png = Path.ChangeExtension(candidate.Replace('\\', '/'), ".png");
            string path = "res://gmap/map/" + png;
            byte[] bytes = Assets.ReadBytes(path);
            if (bytes == null) continue;
            var image = new Image();
            if (image.LoadPngFromBuffer(bytes) != Error.Ok) continue;
            if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
            State.UI.Minimap.Entity.BaseUv = ET.WorldEditor.Game.MinimapViewSystem.ContentUv(image);
            State.UI.Minimap.Entity.Blight = State.UI.Minimap.Entity.AddChild<MinimapBlightTexture, Image, UiRect>(image, State.UI.Minimap.Entity.BaseUv);
            Log.Info($"[MINIMAP] 底图={png} 有效区={State.UI.Minimap.Entity.BaseUv}");
            return ImageTexture.CreateFromImage(image);
        }

        Log.Warning("[MINIMAP] 未找到小地图底图 (war3mapMap.png)");
        return null;
    }





    private void PingMinimap(System.Numerics.Vector2 world)
    {
        State.UI.Minimap.Entity.Ping(world);
    }

    private void UpdateMinimap(float delta)
    {
        if (State.Visual.World.Entity.NewHud == null || State.Visual.World.Entity.Map.Entity == null) return;

        ET.Client.MinimapView minimap = State.UI.Minimap.Entity;
        minimap.TickPings(delta);

        IReadOnlyList<Unit> minimapSource = State.Sim.AllUnits;
        minimap.UpdateUnits(State.Visual.Fog.Entity.Fog.Entity, minimapSource, State.Sim.ViewPlayer,
            player => player == State.Sim.ViewPlayer || AreAllied(player, State.Sim.ViewPlayer));
        minimap.UpdateCamps(minimapSource, State.Visual.Fog.Entity.Fog.Entity, State.Sim.ViewPlayer,
            State.Visual.World.Entity.Map.Entity.Info?.MaskedAreasPartiallyVisible ?? false, State.Visual.World.Entity.NewHud.Minimap.MiscData);

        State.Visual.World.Entity.NewHud.Minimap.CameraRect = VisibleWorldRect();
        RefreshMinimapBlight();
        State.Visual.World.Entity.NewHud.Minimap.Update(State.Visual.World.Entity.MapUiBounds, minimap.Units, State.Sim.ViewPlayer, State.Sim.ViewPlayer,
            FogTexture(), FogUvRect(), minimap.Pings, minimap.Icons,
            Time.GetTicksMsec() / 1000f);
    }

    private void RefreshMinimapBlight()
    {
        if (State.UI.Minimap.Entity?.Blight.Entity == null || State.Visual.World.Entity.NewHud == null) return;
        if (!State.UI.Minimap.Entity.Blight.Entity.Update(State.Visual.TerrainBuilder != null ? State.Visual.TerrainBuilder.Blight : default, State.Visual.World.Entity.MapUiBounds,
            State.Visual.World.Entity.NewHud.Minimap.MiscData.Entity.BlightMask)) return;
        State.Visual.World.Entity.NewHud.Minimap.SetMapTexture(State.UI.Minimap.Entity.Blight.Entity.Texture, State.UI.Minimap.Entity.BaseUv);
    }



    private NVector4 VisibleWorldRect()
    {
        Camera3D camera = State.Visual.Camera.Camera;
        Vector2 size = GetViewport().GetVisibleRect().Size;
        Vector2[] corners =
        {
            new(0f, 0f), new(size.X, 0f), new(0f, size.Y), new(size.X, size.Y),
        };

        float planeY = State.Visual.Camera.Target.Y;
        float minX = float.MaxValue, minZ = float.MaxValue;
        float maxX = float.MinValue, maxZ = float.MinValue;
        int hits = 0;
        foreach (Vector2 corner in corners)
        {
            Vector3 origin = camera.ProjectRayOrigin(corner);
            Vector3 direction = camera.ProjectRayNormal(corner);
            if (Mathf.Abs(direction.Y) < 0.0001f) continue;
            float travel = (planeY - origin.Y) / direction.Y;
            if (travel <= 0f) continue;
            Vector3 point = origin + direction * travel;
            minX = Mathf.Min(minX, point.X);
            minZ = Mathf.Min(minZ, point.Z);
            maxX = Mathf.Max(maxX, point.X);
            maxZ = Mathf.Max(maxZ, point.Z);
            hits++;
        }

        if (hits < 2)
        {
            Vector3 target = State.Visual.Camera.Target;
            return new NVector4(-target.X - 700f, target.Z - 500f,
                -target.X + 700f, target.Z + 500f);
        }
        return new NVector4(-maxX, minZ, -minX, maxZ);
    }

    internal bool IsScreenPointOverHud(Vector2 screenPoint)
        => State.Visual.World.Entity.NewHud?.IsScreenPointOverHud(screenPoint) == true;

    private void RefreshHud()
    {
        PlayerSlot slot = Slot(State.Sim.ViewPlayer);
        GameHudUI?.SetResources(GoldOf(slot.Id), LumberOf(slot.Id), FoodUsedOf(slot.Id), FoodCapOf(slot.Id));
        GameHudUI?.SetClock(State.Visual.TodHours);
        State.Visual.World.Entity.NewHud?.UpdateIdleWorkers(WorkerUiCandidates(), State.Sim.ViewPlayer, Time.GetTicksMsec() / 1000f);
        UpdateQueueLabel();
        UpdateUnitSummary();
        UpdateGroundItemDetail();
        UpdateScriptPanels();
    }


    private void ApplyServerScriptPanels(ET.M2C_War3Notice message)
    {
        State.UI.ScriptPanels.Entity.Quests.Clear();
        State.UI.ScriptPanels.Entity.Defeats.Clear();
        State.UI.ScriptPanels.Entity.TimedTexts.Clear();
        State.UI.ScriptPanels.Entity.Dialog = null;
        foreach (ET.War3QuestInfo quest in message.Quests)
        {
            var items = new List<ET.OpenWC3.Game.JassGameNatives.QuestItemView>();
            foreach (string line in quest.Objectives)
            {
                int split = line.IndexOf('|');
                items.Add(new ET.OpenWC3.Game.JassGameNatives.QuestItemView(
                    split >= 0 ? line[(split + 1)..] : line, split >= 0 && line[0] == '1'));
            }
            State.UI.ScriptPanels.Entity.Quests.Add(new ET.OpenWC3.Game.JassGameNatives.QuestView(quest.Title,
                quest.Description, quest.IconPath, quest.Required, quest.Completed,
                quest.Discovered, quest.Failed, quest.Enabled, items,
                string.Intern(quest.Title ?? "")));
        }
        foreach (string condition in message.DefeatConditions)
            State.UI.ScriptPanels.Entity.Defeats.Add(new ET.OpenWC3.Game.JassGameNatives.DefeatConditionView(condition));
        foreach (ET.War3TimedTextInfo timed in message.TimedTexts)
            State.UI.ScriptPanels.Entity.TimedTexts.Add(new ET.OpenWC3.Game.JassGameNatives.TimedTextView(
                timed.PlayerId, timed.X, timed.Y, timed.Remaining, timed.Text));
        if (message.Dialog is { } dialogInfo)
        {
            var buttons = new List<ET.OpenWC3.Game.JassGameNatives.DialogButtonView>();
            foreach (string line in dialogInfo.Buttons)
            {
                string[] parts = line.Split('|', 4);
                if (parts.Length < 4) continue;
                buttons.Add(new ET.OpenWC3.Game.JassGameNatives.DialogButtonView(
                    int.TryParse(parts[0], out int id) ? id : 0, parts[3],
                    int.TryParse(parts[1], out int hotkey) ? hotkey : 0, parts[2] == "1"));
            }
            State.UI.ScriptPanels.Entity.Dialog = new ET.OpenWC3.Game.JassGameNatives.DialogView(
                dialogInfo.Id, dialogInfo.Message, buttons);
        }
        State.UI.ScriptPanels.Entity.CapturedMs = Time.GetTicksMsec();
        State.UI.ScriptPanels.Entity.Ready = true;
    }

    private void UpdateScriptPanels()
    {
        if (State.Visual.World.Entity.NewHud == null || !State.UI.ScriptPanels.Entity.Ready) return;
        float elapsed = (float)((Time.GetTicksMsec() - State.UI.ScriptPanels.Entity.CapturedMs) / 1000.0);
        var timed = new List<ET.OpenWC3.Game.JassGameNatives.TimedTextView>(State.UI.ScriptPanels.Entity.TimedTexts.Count);
        foreach (ET.OpenWC3.Game.JassGameNatives.TimedTextView entry in State.UI.ScriptPanels.Entity.TimedTexts)
            timed.Add(new ET.OpenWC3.Game.JassGameNatives.TimedTextView(
                entry.PlayerId, entry.X, entry.Y,
                MathF.Max(0f, entry.Remaining - elapsed), entry.Text)
            {
                MessageId = entry.MessageId,
            });
        State.Visual.World.Entity.NewHud.UpdateScriptPanels(State.UI.ScriptPanels.Entity.Quests, State.UI.ScriptPanels.Entity.Defeats, timed);
        State.Visual.World.Entity.NewHud.UpdateDialogs(State.UI.ScriptPanels.Entity.Dialog);
    }

    private void UpdateCommandCard() => State.Visual.World.Entity.Hud?.RefreshCommands();


    /// <summary>
    /// 点选择面板里的头像（客户端 OnSelectionGroupClicked）：
    /// 乘客图标 = 让他下车；待施法的单位目标 = 打这个目标；
    /// 再点已聚焦的那格 = 退出编队只留它；其余只换主位，整队成员一个不丢。
    /// </summary>
    private void OnSelectionGroupClicked(Unit unit)
    {
        if (unit == null) return;
        Unit primary = PrimarySelection();
        if (primary != null && unit.CargoHolderId == primary.SimulationId)
        {
            if (!CanControl(primary)) return;
            bool released = ReleaseSimCargo(primary, unit);
            if (released) RefreshSelection();
            return;
        }
        if (TryCastOnUnit(unit)) return;
        if (ReferenceEquals(primary, unit) && State.UI.Selected.Count > 1)
            SelectPresented(unit, false);
        else
            SelectPresentedFromGroup(unit);
    }

    /// <summary>
    /// 命令卡的组成（客户端 CommandCardBuilder.Build 的入口）：学习页 / 建造页优先，
    /// 否则按主位 + 全队成员聚合；选目标与放置模式把第 12 格换成取消。
    /// </summary>
    private List<CommandEntry> BuildCommandEntries()
    {
        State.Visual.World.Entity.Hud?.SetInventory(null);
        Unit primary = PrimarySelection();
        if (primary == null) return new List<CommandEntry>();
        CloseStaleSpellBook(primary);

        // 物品格跟着主位英雄走（客户端 InventoryFrame 也是独立于命令卡翻页的）；
        // 敌方英雄按 Misc.GameplayConfig.DisplayEnemyInventory 只读显示（NativeInventoryTooltip.ShowInventory）。
        bool controlsPrimary = CanControl(primary);
        Unit shopBuyer = primary.Type?.IsShop == true ? ShopBuyerOf(primary) : null;
        if (shopBuyer != null)
            AddInventoryCommands(shopBuyer, false);
        else if (primary.Inventory.Usable && (controlsPrimary || GameplayConfig().DisplayEnemyInventory))
            AddInventoryCommands(primary, controlsPrimary);

        if (!TryEtCommandSlots(primary, out ET.OpenWC3.NativeCommandSlotView[] slots))
            return new List<CommandEntry>();
        var commands = new List<CommandEntry>();
        foreach (ET.OpenWC3.NativeCommandSlotView view in slots)
            commands.Add(ToCommandEntry(view));
        if (primary.EtVitals.Entity?.PurchaseRange > 0f) AddShopBuyerCommand(commands, primary);
        ApplyEtCooldowns(primary, commands);
        return commands;
    }

    private void CloseStaleSpellBook(Unit primary)
    {
        if (State.Visual.World.Entity.NewHud is not { SpellBookOpen: true }) return;
        if (State.Visual.World.Entity.NewHud.SpellBookOwnerId == primary.SimulationId && primary.SimAlive) return;
        State.Visual.World.Entity.NewHud.BackFromSpellBook();
    }


    private int CurrentMenuMode() => State.Visual.World.Entity.NewHud is { LearnMenuOpen: true } ? (int)ET.OpenWC3.NativeCommandMenuMode.Learn
        : State.Visual.World.Entity.NewHud is { BuildMenuOpen: true } ? (int)ET.OpenWC3.NativeCommandMenuMode.Build
        : (int)ET.OpenWC3.NativeCommandMenuMode.Normal;

    private int CurrentRefresh() => State.UI.CommandInteraction is { IsBuildingPlacement: true } ? (int)ET.OpenWC3.NativeCommandRefresh.Placement
        : State.UI.CommandInteraction is { HasPending: true } ? (int)ET.OpenWC3.NativeCommandRefresh.Target
        : (int)ET.OpenWC3.NativeCommandRefresh.Normal;

    private string CurrentSpellBookId() => State.Visual.World.Entity.NewHud is { SpellBookOpen: true } ? State.Visual.World.Entity.NewHud.CurrentSpellBookId ?? "" : "";

    private void SyncCommandCardContext()
    {
        ET.Scene server = EtUnitWorld?.ServerScene.Entity;
        if (server == null) return;
        int menuMode = CurrentMenuMode();
        int refresh = CurrentRefresh();
        string spellBookId = CurrentSpellBookId();
        if (menuMode == State.UI.CommandCardSync.Entity.MenuMode && refresh == State.UI.CommandCardSync.Entity.Refresh && spellBookId == State.UI.CommandCardSync.Entity.SpellBookId) return;
        State.UI.CommandCardSync.Entity.MenuMode = menuMode;
        State.UI.CommandCardSync.Entity.Refresh = refresh;
        State.UI.CommandCardSync.Entity.SpellBookId = spellBookId;
        ET.C2M_War3CommandCardContext message = ET.C2M_War3CommandCardContext.Create();
        message.MenuMode = menuMode;
        message.Refresh = refresh;
        message.SpellBookId = spellBookId;
        message.PlayerId = State.Sim.ViewPlayer;
        var sender = server.GetComponent<ET.ProcessInnerSender>();
        ET.War3ClientSend.Instance?.Send?.Invoke(sender,
            new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
    }

    private ET.OpenWC3.NativeCommandSlotView[] ResolveCommandSlots(Unit primary)
    {
        if (TryEtCommandSlots(primary, out ET.OpenWC3.NativeCommandSlotView[] slots)) return slots;
        return new ET.OpenWC3.NativeCommandSlotView[UI.CommandCardBuilder.SlotCount];
    }

    private bool TryEtCommandSlots(Unit primary, out ET.OpenWC3.NativeCommandSlotView[] slots)
    {
        slots = null;
        ET.War3CommandCardComponent card = ClientScene.Entity?.GetComponent<ET.War3CommandCardComponent>();
        if (!EtCommandCardMatches(card, primary)) return false;
        slots = new ET.OpenWC3.NativeCommandSlotView[UI.CommandCardBuilder.SlotCount];
        for (int i = 0; i < card.Slots.Count && i < slots.Length; i++)
        {
            War3CommandSlotInfo info = card.Slots[i];
            if (info.Slot == i) slots[i] = ToNativeCommandSlot(info);
        }
        return true;
    }

    private bool EtCommandCardMatches(ET.War3CommandCardComponent card, Unit primary)
    {
        if (card == null || primary == null) return false;
        if (card.OwnerUnitId != primary.SimulationId) return false;
        if (card.MenuMode != CurrentMenuMode()) return false;
        if ((card.SpellBookId ?? "") != CurrentSpellBookId()) return false;
        if (card.Refresh != CurrentRefresh()) return false;
        if (card.SelectionIds.Count != State.UI.Selected.Count) return false;
        for (int i = 0; i < State.UI.Selected.Count; i++)
            if (card.SelectionIds[i] != State.UI.Selected[i].SimulationId) return false;
        return true;
    }

    private static ET.OpenWC3.NativeCommandSlotView ToNativeCommandSlot(War3CommandSlotInfo info)
    {
        UiNativeCommandBinding binding = info.HasBinding
            ? new UiNativeCommandBinding(info.BindingSource, info.BindingAction, info.BindingFlags,
                info.BindingPairedAction, info.BindingPairedFlags)
            : null;
        return new ET.OpenWC3.NativeCommandSlotView(info.Slot, (ET.OpenWC3.Game.GameUiCommandKind)info.Kind,
            info.Action, info.Flags, info.Enabled, info.Active, info.Icon, info.Hotkey,
            info.Payload, info.Tip, info.Ubertip, info.Costs, info.Overlay,
            info.CooldownRemaining, info.CooldownTotal, info.CooldownRatio, info.IconTint,
            info.SupportsAutoCast, binding);
    }

    private void ApplyEtCooldowns(Unit primary, List<CommandEntry> commands)
    {
        if (primary == null) return;
        ET.War3UnitAbilityComponent abilities = EtUnitWorld?
            .ClientUnit(primary.SimulationId)?.GetComponent<ET.War3UnitAbilityComponent>();
        if (abilities == null || abilities.Cooldowns.Count == 0) return;

        foreach (CommandEntry command in commands)
        {
            if (string.IsNullOrEmpty(command.Payload)) continue;
            foreach (var cooldown in abilities.Cooldowns)
            {
                if (!string.Equals(cooldown.Rawcode, command.Payload,
                        StringComparison.OrdinalIgnoreCase)) continue;
                command.CooldownRemaining = cooldown.Remaining;
                command.CooldownTotal = cooldown.Total;
                command.CooldownRatio = cooldown.Total <= 0.01f
                    ? -1f : Mathf.Clamp(cooldown.Remaining / cooldown.Total, 0f, 1f);
                break;
            }
        }
    }


    private CommandEntry ToCommandEntry(ET.OpenWC3.NativeCommandSlotView view)
    {
        var entry = new CommandEntry
        {
            Id = view.Payload,
            Name = view.Tip ?? DefaultCommandName(view.Kind),
            Tooltip = view.Ubertip,
            TooltipCosts = view.Costs,
            StructuredCostOnly = view.Costs != null,
            Kind = (UiCommandKind)(int)view.Kind,
            Payload = view.Payload,
            SlotIndex = view.Slot,
            Hotkey = view.Hotkey,
            Icon = string.IsNullOrWhiteSpace(view.Icon) ? null : TechTree.Icon(view.Icon),
            Enabled = view.Enabled,
            Active = view.Active,
            Overlay = view.Overlay,
            Routed = true,
            CooldownRemaining = view.CooldownRemaining,
            CooldownTotal = view.CooldownTotal,
            CooldownRatio = view.CooldownRatio,
            IconTint = view.IconTint,
            SupportsAutoCast = view.SupportsAutoCast,
            NativeBinding = view.Binding,
        };
        return entry;
    }

    private static string DefaultCommandName(ET.OpenWC3.Game.GameUiCommandKind kind) => kind switch
    {
        ET.OpenWC3.Game.GameUiCommandKind.Move => "移动",
        ET.OpenWC3.Game.GameUiCommandKind.Stop => "停止",
        ET.OpenWC3.Game.GameUiCommandKind.Hold => "保持位置",
        ET.OpenWC3.Game.GameUiCommandKind.AttackMove => "攻击",
        ET.OpenWC3.Game.GameUiCommandKind.Patrol => "巡逻",
        ET.OpenWC3.Game.GameUiCommandKind.OpenLearnSkills => "学习技能",
        ET.OpenWC3.Game.GameUiCommandKind.OpenBuild => "建造建筑",
        ET.OpenWC3.Game.GameUiCommandKind.Back => "返回",
        ET.OpenWC3.Game.GameUiCommandKind.Rally => "设置集结点",
        _ => kind.ToString(),
    };

    private void CancelPendingMode()
    {
        State.UI.CommandInteraction.CancelPending();
        UpdateCommandCard();
    }

    private void BackMenu()
    {
        State.Visual.World.Entity.NewHud?.BackMenu();
        UpdateCommandCard();
    }

    /// <summary>
    /// 物品拖放结算（客户端 HandleInventoryDragReleased）：
    /// 栏内换格 → 友方英雄转交 → 友方商店卖出 → 否则落到指针下的地面。
    /// </summary>
    private void HandleInventoryDragReleased(int fromSlot, int toSlot, System.Numerics.Vector2 uiPosition)
    {
        Unit source = PrimarySelection();
        if (source == null || !source.SimAlive || !CanControl(source)) return;
        if (fromSlot < 0 || fromSlot >= source.Inventory.Length) return;
        Item item = source.Inventory[fromSlot];
        if (item?.Type == null) return;

        if (toSlot >= 0)
        {
            if (!MoveInventorySlot(source, fromSlot, toSlot))
                State.Visual.World.Entity.Hud?.SetHint($"{item.Type.Value.Name} 换不了：那一格的东西不能丢");
            return;
        }

        Vector2 screen = State.Visual.World.Entity.NewHud != null ? State.Visual.World.Entity.NewHud.UiToScreen(uiPosition) : Vector2.Zero;
        Unit allyHero = PickUnit(screen, unit => unit.SimAlive && unit.IsHero
            && AreAllied(unit.Player, source.Player));
        if (allyHero != null && !ReferenceEquals(allyHero, source))
        {
            if (GiveSimItem(source, fromSlot, allyHero)) return;
            State.Visual.World.Entity.Hud?.SetHint($"{allyHero.Type.Name} 的物品栏已满");
            PlayUiSound("InventoryFullSound", source.Position, source.Player);
        }

        // 商店不要求同盟：命令卡上的"卖"本来也是按 IsShop 选店（中立商店同样收）。
        Unit shop = PickUnit(screen, unit => unit.SimAlive && unit.Type != null && unit.Type.IsShop);
        if (shop != null && item.Type.Value.Droppable)
        {
            SellItemToShop(shop, source, fromSlot);
            return;
        }

        if (!item.Type.Value.Droppable)
        {
            State.Visual.World.Entity.Hud?.SetHint("该物品无法丢弃");
            return;
        }

        Vector3 dropAt = TryGroundPoint(screen, out Vector3 ground) ? ground : source.Position;
        if (!DropSimItem(source, fromSlot, dropAt))
        {
            State.Visual.World.Entity.Hud?.SetHint("该物品无法丢弃");
            return;
        }
    }

    private void SellItemToShop(Unit shop, Unit seller, int slot)
    {
        if (!SellSimItem(seller, shop, slot)) State.Visual.World.Entity.Hud?.SetHint("这个卖不掉");
    }

    internal void BeginBuildPlacementPreview(string rawcode, Unit worker, bool itemBuild)
    {
        PlayerSlot slot = Slot(State.Sim.ViewPlayer);
        War3UnitType type = UnitFactory.Get(rawcode);
        if (type == null || slot == null) return;
        if (!itemBuild && (GoldOf(slot.Id) < type.GoldCost || LumberOf(slot.Id) < type.LumberCost))
        {
            PlayNoResourceSound(slot, type);
            State.Visual.World.Entity.Hud?.SetHint($"资源不足：需要 {type.GoldCost} 金 / {type.LumberCost} 木");
            return;
        }
        State.UI.BuildPlacementRawcode = rawcode;
        State.UI.BuildPlacementHasPoint = false;
        State.UI.BuildPlacementValid = false;
        CreatePlacementPreview(rawcode);
        State.Visual.World.Entity.Hud?.SetHint($"选择位置放置 {type.Name}（左键确认，右键取消）");
    }


    internal void InvalidateBuildPlacementPreview()
    {
        State.UI.BuildPlacementValid = false;
        State.UI.BuildPlacementHasPoint = false;
        State.UI.BuildQuery.Entity.HasReply = false;
        State.UI.BuildQuery.Entity.ReplyHasPoint = false;
    }

    internal void ClearBuildPlacementPreview()
    {
        State.UI.BuildPlacementRawcode = null;
        State.UI.BuildPlacementHasPoint = false;
        State.UI.BuildQuery.Entity.HasReply = false;
        State.UI.BuildQuery.Entity.ReplyHasPoint = false;
        State.UI.BuildQuery.Entity.TapPending = false;
        ClearPlacementPreview();
    }

    internal void RequestBuildTap(string rawcode, Vector2 screen, Unit worker)
    {
        State.UI.BuildQuery.Entity.TapPending = true;
        UpdateBuildPlacementPreview(rawcode, screen, worker, true, false);
    }

    internal void HandleBuildQueryReply(ET.M2C_War3BuildQuery message)
    {
        if (message.QueryId != State.UI.BuildQuery.Entity.Awaiting) return;
        State.UI.BuildQuery.Entity.HasReply = true;
        State.UI.BuildQuery.Entity.ReplyValid = message.Valid;
        State.UI.BuildQuery.Entity.ReplyHasPoint = message.HasPoint
            && message.Rawcode == State.UI.BuildPlacementRawcode;
        State.UI.BuildQuery.Entity.ReplyPoint = new Vector3(message.X, message.Y, message.Z);
        if (!State.UI.BuildQuery.Entity.TapPending || !State.UI.BuildQuery.Entity.ReplyHasPoint || !State.UI.BuildQuery.Entity.ReplyValid) return;
        State.UI.BuildQuery.Entity.TapPending = false;
        State.UI.CommandInteraction.SubmitPendingBuildTap(State.UI.BuildQuery.Entity.ReplyPoint, message.Rawcode);
    }

    private bool NeedsBuildQuery(string rawcode, Unit worker, bool itemBuild, Vector3 ground)
    {
        long workerId = worker?.SimulationId ?? 0;
        if (State.UI.BuildQuery.Entity.SentRawcode != rawcode || State.UI.BuildQuery.Entity.SentWorker != workerId
            || State.UI.BuildQuery.Entity.SentItemBuild != itemBuild) return true;
        if (State.UI.BuildQuery.Entity.Awaiting == 0) return true;
        if (!State.UI.BuildQuery.Entity.HasReply && Time.GetTicksMsec() - State.UI.BuildQuery.Entity.SentMs > 250.0) return true;
        if (Time.GetTicksMsec() - State.UI.BuildQuery.Entity.SentMs < 120.0) return false;
        return State.UI.BuildQuery.Entity.SentPoint.DistanceTo(ground) > 48f;
    }

    private void SendBuildQuery(string rawcode, Unit worker, bool itemBuild, Vector3 ground,
        bool findNearest)
    {
        ET.Scene server = EtUnitWorld?.ServerScene.Entity;
        if (server == null) return;
        var sender = server.GetComponent<ET.ProcessInnerSender>();
        Action<ET.ProcessInnerSender, ET.FiberInstanceId, ET.IMessage> send =
            ET.War3ClientSend.Instance?.Send;
        if (sender == null || send == null) return;
        State.UI.BuildQuery.Entity.Serial++;
        ET.C2M_War3BuildQuery message = ET.C2M_War3BuildQuery.Create();
        message.QueryId = State.UI.BuildQuery.Entity.Serial;
        message.Rawcode = rawcode;
        message.X = ground.X;
        message.Y = ground.Y;
        message.Z = ground.Z;
        message.SourceUnitId = worker?.SimulationId ?? 0;
        message.ItemBuild = itemBuild;
        message.FindNearest = findNearest;
        message.PlayerId = State.Sim.ViewPlayer;
        send(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        State.UI.BuildQuery.Entity.Awaiting = State.UI.BuildQuery.Entity.Serial;
        State.UI.BuildQuery.Entity.SentRawcode = rawcode;
        State.UI.BuildQuery.Entity.SentWorker = worker?.SimulationId ?? 0;
        State.UI.BuildQuery.Entity.SentItemBuild = itemBuild;
        State.UI.BuildQuery.Entity.SentFindNearest = findNearest;
        State.UI.BuildQuery.Entity.SentPoint = ground;
        State.UI.BuildQuery.Entity.SentMs = Time.GetTicksMsec();
        State.UI.BuildQuery.Entity.HasReply = false;
    }

    internal void UpdateBuildPlacementPreview(string rawcode, Vector2 screen, Unit worker,
        bool findNearestValid, bool itemBuild)
    {
        if (State.UI.BuildPlacementRawcode != rawcode || State.UI.PlacementGhost == null)
            BeginBuildPlacementPreview(rawcode, worker, itemBuild);
        if (State.UI.PlacementGhost == null || !TryGroundPoint(screen, out Vector3 ground)) return;
        War3UnitType type = UnitFactory.Get(rawcode);
        if (type == null) return;

        if (NeedsBuildQuery(rawcode, worker, itemBuild, ground) || State.UI.BuildQuery.Entity.SentFindNearest != findNearestValid)
            SendBuildQuery(rawcode, worker, itemBuild, ground, findNearestValid);
        if (!State.UI.BuildQuery.Entity.HasReply || !State.UI.BuildQuery.Entity.ReplyHasPoint || State.UI.BuildQuery.Entity.ReplyPoint.DistanceTo(ground) > 64f)
        {
            State.UI.BuildPlacementHasPoint = false;
            State.UI.BuildPlacementValid = false;
            State.UI.PlacementGhost.Visible = false;
            return;
        }

        Vector3 world = State.UI.BuildQuery.Entity.ReplyPoint;
        world.Y = State.Visual.World.Entity.Map.Entity == null ? ground.Y : MapWorldBuilder.HeightAt(State.Visual.World.Entity.Map.Entity.Terrain, world.X, world.Z);
        State.UI.BuildPlacementPoint = world;
        State.UI.BuildPlacementHasPoint = true;
        State.UI.BuildPlacementValid = State.UI.BuildQuery.Entity.ReplyValid;
        State.UI.PlacementGhost.Visible = true;
        State.UI.PlacementGhost.Position = world + new Vector3(0f, 2f, 0f);
    }

    private void FrameBuildPlacement()
    {
        if (State.UI.PlacementOverlay == null) return;
        bool active = State.UI.PlacementGhost != null && State.UI.BuildPlacementHasPoint
            && State.UI.BuildPlacementRawcode != null;
        War3UnitType type = active ? UnitFactory.Get(State.UI.BuildPlacementRawcode) : null;
        State.UI.PlacementOverlay.Entity?.Frame(State.Sim.AllUnits, StatusBarVisible, active && type != null, type,
            ToMap(State.UI.BuildPlacementPoint), State.UI.BuildPlacementValid,
            unit => ToMap(unit.Position), PlacementSurfaceAt);
    }

    private Vector3 PlacementSurfaceAt(float mapX, float mapY)
    {
        Vector3 world = ToWorld(mapX, mapY);
        world.Y = State.Visual.World.Entity.Map.Entity == null ? 0f : MapWorldBuilder.HeightAt(State.Visual.World.Entity.Map.Entity.Terrain, world.X, world.Z);
        return world;
    }

    internal bool IsBuildPlacementPreviewHit(Vector2 screen)
    {
        if (!State.UI.BuildPlacementHasPoint || State.UI.PlacementGhost == null) return false;
        if (!TryGroundPoint(screen, out Vector3 ground)) return false;
        Vector2 requested = ToMap(ground);
        Vector2 current = ToMap(State.UI.BuildPlacementPoint);
        return requested.DistanceTo(current) <= 32f;
    }




    private void CreatePlacementPreview(string buildingId)
    {
        ClearPlacementPreview();
        War3UnitType type = UnitFactory.Get(buildingId);
        if (type == null) return;

        PackedScene scene = Assets.LoadScene(type.ModelPath);
        if (scene == null) return;
        State.UI.PlacementGhost = scene.Instantiate<Node3D>();
        State.UI.PlacementGhost.Name = "placement_ghost";
        if (State.UI.PlacementGhost.FindChild("AnimationTree", true, false) is AnimationTree tree)
            tree.Active = false;
        if (State.UI.PlacementGhost.FindChild("AnimationPlayer", true, false) is AnimationPlayer player
            && player.HasAnimation("Stand"))
            player.Play("Stand");
        Shader ghostShader = GD.Load<Shader>("res://assets/shaders/war3_model_blend.gdshader");
        foreach (Node node in State.UI.PlacementGhost.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D mesh || mesh.Mesh == null) continue;
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            if (mesh.MaterialOverride is ShaderMaterial overrideMaterial)
                mesh.MaterialOverride = GhostMaterial(overrideMaterial, ghostShader);
            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                Material material = mesh.GetSurfaceOverrideMaterial(surface)
                    ?? mesh.Mesh.SurfaceGetMaterial(surface);
                if (material is not ShaderMaterial shader) continue;
                ShaderMaterial ghost = GhostMaterial(shader, ghostShader);
                if (ghost == null) continue;
                mesh.SetSurfaceOverrideMaterial(surface, ghost);
            }
        }
        AddChild(State.UI.PlacementGhost);
    }

    private static ShaderMaterial GhostMaterial(ShaderMaterial source, Shader ghostShader)
    {
        string path = source.Shader?.ResourcePath ?? "";
        if (!path.EndsWith("war3_model_opaque.gdshader", StringComparison.OrdinalIgnoreCase)
            && !path.EndsWith("war3_model_blend.gdshader", StringComparison.OrdinalIgnoreCase))
            return null;
        ShaderMaterial ghost = (ShaderMaterial)source.Duplicate();
        if (ghostShader != null) ghost.Shader = ghostShader;
        float layerAlpha = ghost.GetShaderParameter("layer_alpha").AsSingle();
        ghost.SetShaderParameter("layer_alpha", (layerAlpha <= 0f ? 1f : layerAlpha) * 0.45f);
        return ghost;
    }

    private void ClearPlacementPreview()
    {
        State.UI.PlacementGhost?.QueueFree();
        State.UI.PlacementGhost = null;
        State.UI.BuildPlacementValid = false;
        State.UI.BuildPlacementHasPoint = false;
    }

    private void UpdateQueueLabel()
    {
        if (State.Visual.World.Entity.Hud == null) return;
        Unit selected = State.UI.Selected.Count == 1 ? State.UI.Selected[0] : null;

        if (selected != null && selected.SimConstructing)
        {
            string art = selected.Type?.IconPath;
            State.Visual.World.Entity.Hud.SetConstructionRow("建造中",
                Mathf.Clamp(selected.BuildLifeRatio, 0f, 1f),
                string.IsNullOrEmpty(art) ? null : Assets.LoadTexture(art),
                selected.Type?.Name ?? selected.Name ?? "");
            return;
        }

        UpdateSimQueueSlots(selected);
    }

    private void UpdateSimQueueSlots(Unit selected)
    {
        var entries = new List<QueueEntry>();
        ET.War3UnitQueueComponent etQueue = selected == null ? null : EtUnitWorld?
            .ClientUnit(selected.SimulationId)?.GetComponent<ET.War3UnitQueueComponent>();
        if (etQueue != null) AppendEtQueueEntries(etQueue, entries);
        State.Visual.World.Entity.Hud.SetQueueSlots(entries);
    }

    private static Texture2D QueueIconOfSimJob(ET.Client.EconomyTrainJob job)
    {
        if (job.Kind == "research")
        {
            string path = TechTree.UpgradeIconPath(job.Upgrade, job.Level);
            return string.IsNullOrEmpty(path) ? null : Assets.LoadTexture(path);
        }
        if (job.Kind == "upgrade")
        {
            War3UnitType target = UnitFactory.Get(job.TargetId);
            return target == null || string.IsNullOrEmpty(target.IconPath) ? null : Assets.LoadTexture(target.IconPath);
        }
        return job.Type == null || string.IsNullOrEmpty(job.Type.IconPath)
            ? null : Assets.LoadTexture(job.Type.IconPath);
    }

    private static void AppendEtQueueEntries(ET.War3UnitQueueComponent queue, List<QueueEntry> entries)
    {
        int count = Math.Min(5, queue.Items.Count);
        for (int index = 0; index < count; index++)
        {
            War3QueueStateInfo info = queue.Items[index];
            var kind = (ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind)info.Kind;
            string name;
            string action;
            Texture2D icon;
            bool showsFrame = true;
            switch (kind)
            {
                case ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Research:
                {
                    ET.OpenWC3.Game.UpgradeTypeData upgrade = TechTree.Upgrade(info.Rawcode);
                    name = $"研究 {TechTree.UpgradeName(upgrade, info.Level)}";
                    action = "研究中";
                    string path = TechTree.UpgradeIconPath(upgrade, info.Level);
                    icon = string.IsNullOrEmpty(path) ? null : Assets.LoadTexture(path);
                    showsFrame = false;
                    break;
                }
                case ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.BuildingUpgrade:
                {
                    War3UnitType target = UnitFactory.Get(info.Rawcode);
                    name = $"升级 {target?.Name ?? info.Rawcode}";
                    action = "升级中";
                    icon = target == null || string.IsNullOrEmpty(target.IconPath)
                        ? null : Assets.LoadTexture(target.IconPath);
                    showsFrame = false;
                    break;
                }
                case ET.OpenWC3.Game.RuntimeProductionQueueAbility.JobKind.Revival:
                {
                    War3UnitType target = UnitFactory.Get(info.Rawcode);
                    name = $"复活 {target?.Name ?? info.Rawcode}";
                    action = "复活中";
                    icon = target == null || string.IsNullOrEmpty(target.IconPath)
                        ? null : Assets.LoadTexture(target.IconPath);
                    break;
                }
                default:
                {
                    War3UnitType target = UnitFactory.Get(info.Rawcode);
                    name = $"训练 {target?.Name ?? info.Rawcode}";
                    action = "训练中";
                    icon = target == null || string.IsNullOrEmpty(target.IconPath)
                        ? null : Assets.LoadTexture(target.IconPath);
                    break;
                }
            }

            entries.Add(new QueueEntry
            {
                Icon = icon,
                Name = name,
                Action = action,
                Remaining = info.Remaining,
                Total = info.Total,
                ShowsQueueFrame = showsFrame,
            });
        }
    }

    private bool HasProductionOrder(Unit unit)
    {
        foreach (ET.Client.EconomyTrainJob job in State.UI.Economy.Entity.TrainJobs.Select(jobRef => jobRef.Entity))
            if (job.BuildingId == unit.SimulationId) return true;
        return false;
    }

    private void UpdateUnitSummary()
    {
        if (State.Visual.World.Entity.Hud == null || State.Visual.World.Entity.NewHud == null || State.UI.Selected.Count == 0)
        {
            State.Visual.World.Entity.NewHud?.SetUnitInfo(null);
            return;
        }

        // 多选时头像与命令卡按"主位单位"显示（客户端 State.UI.Selected => Primary），
        // 但信息框只留图标格：客户端多选不显示单位名/攻击/护甲/状态。
        Unit unit = PrimarySelection();
        if (unit == null || !State.UI.Selected.Contains(unit)) unit = State.UI.Selected[0];
        if (State.UI.Selected.Count > 1)
        {
            State.Visual.World.Entity.NewHud.SetPortraitOnly(unit);
            return;
        }
        unit.Producing = HasProductionOrder(unit);
        State.Visual.World.Entity.Hud.UpdateUnitInfo(unit, State.Visual.World.Entity.NewHud.Skin,
            code => PlayerTechLevel(State.Sim.ViewPlayer, RawcodeOf(code)));
    }

    private static string RawcodeOf(int code) => new string(new[]
    {
        (char)(code >> 24), (char)(code >> 16), (char)(code >> 8), (char)code,
    });


    internal bool MoveInventorySlot(Unit unit, int fromSlot, int toSlot)
    {
        if (unit?.Inventory == null || fromSlot == toSlot) return false;
        if (fromSlot < 0 || toSlot < 0 || fromSlot >= Unit.InventorySize || toSlot >= Unit.InventorySize) return false;
        Item moving = unit.Inventory[fromSlot];
        if (moving?.Type == null) return false;
        Item displaced = unit.Inventory[toSlot];
        if (displaced?.Type is { Droppable: false }) return false;
        return SendItemCommand(ET.War3ItemCommandKind.MoveSlot, unit, null, fromSlot,
            unit.Position, 0, false, toSlot);
    }
}
