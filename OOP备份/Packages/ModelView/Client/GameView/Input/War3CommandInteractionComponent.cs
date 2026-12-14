using GameUiCommand = ET.OpenWC3.Game.GameUiCommand;
using GameUiCommandKind = ET.OpenWC3.Game.GameUiCommandKind;
using ET.Client;
using Godot;
using System;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

[EnableClass]
public sealed partial class War3CommandInteractionComponent
    {
        const float AutoCastDoubleTapWindow = 0.3f;

        internal ET.EntityRef<ET.Client.War3SceneStateView> SceneRef;

        War3CommandInteractionState State =>
            SceneRef.Entity.GetComponent<War3CommandInteractionState>()
            ?? SceneRef.Entity.AddComponent<War3CommandInteractionState>();

        GameUiCommand? PendingCommand { get => State.PendingCommand; set => State.PendingCommand = value; }
        Unit BuildWorker { get => PresentationById(State.BuildWorkerId); set => State.BuildWorkerId = value != null ? value.SimulationId : 0; }
        string ItemBuildRawcode { get => State.ItemBuildRawcode; set => State.ItemBuildRawcode = value; }
        int InventoryMoveSlot { get => State.InventoryMoveSlot; set => State.InventoryMoveSlot = value; }
        Unit PendingItemOwner { get => PresentationById(State.PendingItemOwnerId); set => State.PendingItemOwnerId = value != null ? value.SimulationId : 0; }
        int PendingItemSlot { get => State.PendingItemSlot; set => State.PendingItemSlot = value; }
        GameUiCommand? LastAutoCastCommand { get => State.LastAutoCastCommand; set => State.LastAutoCastCommand = value; }
        long LastAutoCastClickTime { get => State.LastAutoCastClickTime; set => State.LastAutoCastClickTime = value; }
        bool? ShiftOverride { get => State.ShiftOverride; set => State.ShiftOverride = value; }

        private Unit PresentationById(int id)
        {
            if (id == 0) return null;
            return SceneRef.Entity?.UnitById(id);
        }

        public War3CommandInteractionComponent(ET.Client.War3SceneStateView scene) => SceneRef = scene;

        public GameUiCommand? Pending => PendingCommand;

        public bool HasPending => PendingCommand != null;

        public bool IsBuildingPlacement => PendingCommand?.Kind == GameUiCommandKind.Build
            || (PendingCommand?.Kind == GameUiCommandKind.UseItem && ItemBuildRawcode != null);

        public string PlacementRawcode => PendingCommand?.Kind == GameUiCommandKind.Build
            ? PendingCommand.Value.Payload
            : ItemBuildRawcode;

        public void CancelPending()
        {
            SceneRef.Entity.CancelItemDropPending();
            PendingItemOwner = null;
            PendingItemSlot = -1;
            PendingCommand = null;
            BuildWorker = null;
            ItemBuildRawcode = null;
            LastAutoCastCommand = null;
            LastAutoCastClickTime = 0;
            SceneRef.Entity.ClearBuildPlacementPreview();
            SceneRef.Entity.UpdatePendingHighlight();
        }

        public void Reset()
        {
            CancelPending();
            InventoryMoveSlot = -1;
        }

        public bool Activate(GameUiCommand command)
        {
            if (command.Kind is GameUiCommandKind.OpenCheatDialog or GameUiCommandKind.CheatAction)
            {
                ActivateCommand(command, SceneRef.Entity.GetPrimarySelection());
                SceneRef.Entity.UpdatePendingHighlight();
                return true;
            }
            if (command.Kind == GameUiCommandKind.Ability)
            {
                Unit bookOwner = SceneRef.Entity.GetPrimarySelection();
                if (bookOwner != null && SceneRef.Entity.EtAbilityOf(bookOwner, command.Payload)?.SpellBook == true)
                {
                    bool opened = ActivateWorld(command);
                    SceneRef.Entity.UpdatePendingHighlight();
                    return opened;
                }
            }
            if (command.NativeBinding is { } binding && (binding.Flags != 0 || binding.PairedFlags != 0))
            {
                Unit selected = SceneRef.Entity.GetPrimarySelection();
                int result = NativeCommandExecution.Execute(command, selected != null,
                    selected is { Removed: false, Alive: true }, SceneRef.Entity.IsMenuPauseRequested(),
                    null, ResolveNativeReference, _ => { },
                    (mapped, _) => ActivateWorld(mapped));
                SceneRef.Entity.UpdatePendingHighlight();
                return result == 1;
            }
            bool handled = ActivateWorld(command);
            SceneRef.Entity.UpdatePendingHighlight();
            return handled;
        }

        static NativeResolvedCommandReference ResolveNativeReference(object reference)
        {
            if (reference is Unit unit && unit is { Removed: false, Alive: true })
                return new(true, NativeCommandClick.ContextTag, unit);
            return new(false, 0, null);
        }

        bool ActivateWorld(GameUiCommand command)
        {
            if (!HandledKind(command.Kind)) return false;
            if (!TryEnterCommand(command, out Unit selected)) return true;
            if (ServerKind(command.Kind))
            {
                CancelPending();
                return SceneRef.Entity.SendGameCommand(command);
            }
            ActivateCommand(command, selected);
            return true;
        }

        static bool ServerKind(GameUiCommandKind kind) => kind is
            GameUiCommandKind.ClearSelection or GameUiCommandKind.RecallControlGroup
            or GameUiCommandKind.SetControlGroup or GameUiCommandKind.LearnSkill
            or GameUiCommandKind.Stop or GameUiCommandKind.Hold
            or GameUiCommandKind.CancelConstruction or GameUiCommandKind.Train
            or GameUiCommandKind.ReviveHero or GameUiCommandKind.UpgradeBuilding
            or GameUiCommandKind.Research or GameUiCommandKind.CancelTraining
            or GameUiCommandKind.ReturnResources;

        static bool HandledKind(GameUiCommandKind kind) => kind is
            GameUiCommandKind.ClearSelection or GameUiCommandKind.RecallControlGroup
            or GameUiCommandKind.SetControlGroup or GameUiCommandKind.OpenLearnSkills
            or GameUiCommandKind.LearnSkill or GameUiCommandKind.Back
            or GameUiCommandKind.CancelBuildPlacement or GameUiCommandKind.CancelTargeting
            or GameUiCommandKind.OpenBuild or GameUiCommandKind.UseItem
            or GameUiCommandKind.PawnItem or GameUiCommandKind.PurchaseStock
            or GameUiCommandKind.SelectUnit or GameUiCommandKind.Stop
            or GameUiCommandKind.Hold or GameUiCommandKind.CancelConstruction
            or GameUiCommandKind.Train or GameUiCommandKind.ReviveHero
            or GameUiCommandKind.UpgradeBuilding or GameUiCommandKind.Research
            or GameUiCommandKind.CancelTraining or GameUiCommandKind.PassiveAbility
            or GameUiCommandKind.ToggleAutoCast or GameUiCommandKind.ReturnResources
            or GameUiCommandKind.Ability or GameUiCommandKind.Move
            or GameUiCommandKind.AttackMove or GameUiCommandKind.Patrol
            or GameUiCommandKind.Rally or GameUiCommandKind.Build;

        bool TryEnterCommand(GameUiCommand command, out Unit selected)
        {
            selected = SceneRef.Entity.GetPrimarySelection();
            if (selected != null
                && !SceneRef.Entity.CanControl(selected, RequiresAdvancedControl(command.Kind))
                && command.Kind is not GameUiCommandKind.ClearSelection
                and not GameUiCommandKind.RecallControlGroup
                and not GameUiCommandKind.SetControlGroup
                and not GameUiCommandKind.Back
                and not GameUiCommandKind.PurchaseStock
                and not GameUiCommandKind.SelectUnit
                and not GameUiCommandKind.DialogButton)
            {
                if (command.Kind == GameUiCommandKind.Ability) return false;
                CancelPending();
                return false;
            }
            if (selected != null && selected.SimConstructing
                && command.Kind is not GameUiCommandKind.CancelConstruction
                and not GameUiCommandKind.ClearSelection
                and not GameUiCommandKind.RecallControlGroup
                and not GameUiCommandKind.SetControlGroup
                and not GameUiCommandKind.Back
                and not GameUiCommandKind.PurchaseStock
                and not GameUiCommandKind.SelectUnit
                and not GameUiCommandKind.DialogButton)
            {
                ShowCommandError("建筑尚未完成。");
                CancelPending();
                return false;
            }
            return true;
        }

        void ActivateCommand(GameUiCommand command, Unit selected)
        {
            switch (command.Kind)
            {
                case GameUiCommandKind.Back:
                    SceneRef.Entity.GetNewHud()?.BackMenu();
                    CancelPending();
                    SceneRef.Entity.UpdateCommandCard();
                    return;
                case GameUiCommandKind.SelectUnit:
                    ActivateSelectUnit(command);
                    return;
                case GameUiCommandKind.OpenLearnSkills:
                    if (selected != null) SceneRef.Entity.GetNewHud()?.OpenLearnMenu(selected);
                    SceneRef.Entity.UpdateCommandCard();
                    return;
                case GameUiCommandKind.OpenBuild:
                    if (selected != null) SceneRef.Entity.GetNewHud()?.OpenBuildMenu(selected);
                    SceneRef.Entity.UpdateCommandCard();
                    return;
                case GameUiCommandKind.CancelBuildPlacement:
                case GameUiCommandKind.CancelTargeting:
                    CancelTargeting();
                    return;
                case GameUiCommandKind.UseItem:
                    ActivateUseItem(command, selected);
                    return;
                case GameUiCommandKind.PawnItem:
                    ActivatePawnItem(command, selected);
                    return;
                case GameUiCommandKind.PurchaseStock:
                    ActivatePurchaseStock(command, selected);
                    return;
                case GameUiCommandKind.PassiveAbility:
                    PendingCommand = null;
                    return;
                case GameUiCommandKind.ToggleAutoCast:
                    ActivateToggleAutoCast(command, selected);
                    return;
                case GameUiCommandKind.OpenCheatDialog:
                    SceneRef.Entity.ToggleCheatDialog();
                    return;
                case GameUiCommandKind.CheatAction:
                    SceneRef.Entity.ApplyCheat(command.Payload);
                    return;
                case GameUiCommandKind.Ability:
                    ActivateAbility(command, selected);
                    return;
                default:
                    ActivatePendingCommand(command, selected);
                    return;
            }
        }

        void ActivateSelectUnit(GameUiCommand command)
        {
            if (!int.TryParse(command.Payload, out int simulationId)) return;
            foreach (Unit unit in SceneRef.Entity.GetUnits())
            {
                if (unit == null || unit.SimulationId != simulationId) continue;
                SceneRef.Entity.SelectPresentedFromGroup(unit);
                return;
            }
        }

        void CancelTargeting()
        {
            CancelPending();
            SceneRef.Entity.UpdateCommandCard();
        }

        static bool RequiresAdvancedControl(GameUiCommandKind kind) => kind is
            GameUiCommandKind.OpenBuild or GameUiCommandKind.Build
            or GameUiCommandKind.OpenLearnSkills or GameUiCommandKind.LearnSkill
            or GameUiCommandKind.Train or GameUiCommandKind.Research
            or GameUiCommandKind.UpgradeBuilding or GameUiCommandKind.ReviveHero
            or GameUiCommandKind.CancelConstruction or GameUiCommandKind.CancelTraining
            or GameUiCommandKind.UseItem or GameUiCommandKind.PawnItem;

        public bool IssueAt(Vector2 screen) => IssueAtCore(screen, false);

        public bool IssueTouchAt(Vector2 screen) => IssueAtCore(screen, true);

        bool IssueAtCore(Vector2 screen, bool touch)
        {
            if (PendingCommand is not { } command) return false;
            Unit source = command.Kind == GameUiCommandKind.Build ? BuildWorker : SceneRef.Entity.GetPrimarySelection();
            if (!SceneRef.Entity.CanControl(source, RequiresAdvancedControl(command.Kind)))
            {
                CancelPending();
                return true;
            }
            if (command.Kind == GameUiCommandKind.Build) return HandleBuildTap(screen, command);
            if (command.Kind == GameUiCommandKind.UseItem && ItemBuildRawcode != null)
                return HandleItemBuildTap(screen, command);
            Unit selected = SceneRef.Entity.GetPrimarySelection();
            if (selected == null) return false;
            if (command.Kind == GameUiCommandKind.EntangleGoldMine)
            {
                Unit mine = SceneRef.Entity.PickUnit(screen, unit => unit.SimAlive && !unit.Removed
                    && unit.MineKind == 1);
                if (mine == null)
                {
                    ShowCommandError("必须选择中立金矿。");
                    return true;
                }
                SceneRef.Entity.SendTargetCommand(GameUiCommandKind.EntangleGoldMine,
                    selected, mine, mine.Position, "", false);
                PendingCommand = null;
                return true;
            }
            if (selected.SimConstructing && command.Kind != GameUiCommandKind.CancelConstruction)
            {
                ShowCommandError("建筑尚未完成。");
                PendingCommand = null;
                return true;
            }

            if (command.Kind == GameUiCommandKind.Ability) return IssueAbilityAt(screen, touch, command, selected);
            if (command.Kind == GameUiCommandKind.UseItem) return IssueUseItemAt(screen, command, selected);
            if (command.Kind == GameUiCommandKind.Rally)
            {
                if (!SceneRef.Entity.TryIssueRallyAt(screen, out _)) return true;
                PendingCommand = null;
                return true;
            }

            bool queued = IsShiftPressed();
            if (command.Kind == GameUiCommandKind.AttackMove)
            {
                Unit target = SceneRef.Entity.PickUnit(screen, unit => unit.SimAlive && !unit.Removed);
                if (target != null)
                {
                    SceneRef.Entity.IssueAttackOrders(target, queued);
                    PendingCommand = null;
                    return true;
                }
            }
            if (command.Kind == GameUiCommandKind.Move)
            {
                Unit followTarget = SceneRef.Entity.PickUnit(screen, IsMoveFollowCandidate);
                if (followTarget != null && TryFollowTarget(followTarget, queued))
                {
                    PendingCommand = null;
                    return true;
                }
            }
            if (!SceneRef.Entity.TryGroundPoint(screen, out Vector3 destination)) return true;
            if (command.Kind == GameUiCommandKind.AttackMove) SceneRef.Entity.IssueAttackMoveOrders(destination, queued);
            else if (command.Kind == GameUiCommandKind.Move) SceneRef.Entity.IssueMoveOrders(destination, queued);
            else if (command.Kind == GameUiCommandKind.Patrol) SceneRef.Entity.IssuePatrolOrders(destination, queued);
            PendingCommand = null;
            return true;
        }

        bool TryFollowTarget(Unit target, bool queued)
        {
            if (!SceneRef.Entity.IsGameStartReady()) return false;
            SceneRef.Entity.SendUnitOrder(ET.War3OrderKind.FollowUnit, target.Position, queued, target);
            return true;
        }

        bool IsMoveFollowCandidate(Unit unit)
        {
            if (unit?.SimAlive != true || unit.Removed || unit.Hidden) return false;
            return SceneRef.Entity.AreAllied(SceneRef.Entity.GetViewPlayer(), unit.Player);
        }

        public bool TryIssueUnitTarget(Unit target)
        {
            GameUiCommand? command = PendingCommand;
            if (command?.Kind == GameUiCommandKind.AttackMove && target?.SimAlive == true && !target.Removed)
            {
                if (SceneRef.Entity.CanControl(SceneRef.Entity.GetPrimarySelection()))
                    SceneRef.Entity.IssueAttackOrders(target, IsShiftPressed());
                PendingCommand = null;
                return true;
            }
            if (command?.Kind != GameUiCommandKind.Ability || target?.SimAlive != true) return false;
            Unit selected = SceneRef.Entity.GetPrimarySelection();
            if (selected == null) return false;
            ET.War3AbilityStateInfo ability = SceneRef.Entity.EtAbilityOf(selected, command.Value.Payload);
            if (ability == null || ability.Harvest)
                return false;
            ET.OpenWC3.AbilityTargetMode mode = (ET.OpenWC3.AbilityTargetMode)ability.TargetMode;
            if (mode is not (ET.OpenWC3.AbilityTargetMode.Unit
                or ET.OpenWC3.AbilityTargetMode.UnitOrPoint or ET.OpenWC3.AbilityTargetMode.Any))
                return false;
            if (!SceneRef.Entity.SendTargetCommand(GameUiCommandKind.Ability, selected, target,
                    target.Position, ability.Rawcode, IsShiftPressed()))
                ShowCommandError($"施放 {ability.Name}：无法下达命令");
            PendingCommand = null;
            return true;
        }

        public void UpdatePointer(Vector2 screen)
        {
            if (PendingCommand?.Kind == GameUiCommandKind.Build)
            {
                if (!ValidatePending()) return;
                SceneRef.Entity.UpdateBuildPlacementPreview(PendingCommand.Value.Payload, screen, BuildWorker, false, false);
            }
            else if (PendingCommand?.Kind == GameUiCommandKind.UseItem && ItemBuildRawcode != null)
            {
                SceneRef.Entity.UpdateBuildPlacementPreview(ItemBuildRawcode, screen,
                    SceneRef.Entity.GetPrimarySelection(), false, true);
            }
        }

        public bool ValidatePending()
        {
            if (PendingCommand?.Kind != GameUiCommandKind.Build) return true;
            if (IsUsableBuildWorker(BuildWorker)) return true;
            CancelPending();
            return false;
        }

        bool HandleBuildTap(Vector2 screen, GameUiCommand command)
        {
            if (!ValidatePending()) return true;
            if (!SceneRef.Entity.IsBuildPlacementPreviewHit(screen))
            {
                SceneRef.Entity.RequestBuildTap(command.Payload, screen, BuildWorker);
                return true;
            }
            if (!SceneRef.Entity.IsBuildPlacementValid())
            {
                ShowCommandError("无法在此处建造。");
                return true;
            }
            bool queued = IsShiftPressed();
            SceneRef.Entity.SendTargetCommand(GameUiCommandKind.Build, BuildWorker, null,
                SceneRef.Entity.GetBuildPlacementPoint(), command.Payload, queued);
            if (queued) SceneRef.Entity.InvalidateBuildPlacementPreview();
            else CancelPending();
            return true;
        }

        bool HandleItemBuildTap(Vector2 screen, GameUiCommand command)
        {
            Unit hero = SceneRef.Entity.GetPrimarySelection();
            if (hero?.SimAlive != true || ItemBuildRawcode == null)
            {
                CancelPending();
                return true;
            }
            if (!SceneRef.Entity.IsBuildPlacementPreviewHit(screen))
            {
                SceneRef.Entity.UpdateBuildPlacementPreview(ItemBuildRawcode, screen, hero, false, true);
                return true;
            }
            if (!SceneRef.Entity.IsBuildPlacementValid())
            {
                ShowCommandError("无法在此处建造。");
                return true;
            }
            if (!SceneRef.Entity.SendTargetCommand(GameUiCommandKind.UseItem, hero, null,
                SceneRef.Entity.GetBuildPlacementPoint(), "point", false, command.Slot))
                ShowCommandError("无法在此处建造。");
            CancelPending();
            return true;
        }

        bool IsUsableBuildWorker(Unit worker) => worker != null && worker.SimAlive
            && !worker.Removed && SceneRef.Entity.CanControl(worker, true) && worker.CanMove;

        bool IsShiftPressed() => ShiftOverride ?? Input.IsKeyPressed(Key.Shift);

        public void OverrideShift(bool? value) => ShiftOverride = value;

        void ShowCommandError(string text) => SceneRef.Entity.GetHud()?.SetHint(text);
}
