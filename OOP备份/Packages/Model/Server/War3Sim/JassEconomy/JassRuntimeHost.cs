using System;
using System.Collections.Generic;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public JassGameNatives(World world, int viewPlayer,
        War3ObjectData objects = null)
    {
        World = world;
        ViewPlayer = viewPlayer;
        Objects = objects;
        if (World != null && Objects != null)
        {
            War3GameplayConfig gameplay = World.GameplayConfig;
            War3DeathConfig death = War3DeathConfig.FromObjectData(Objects,
                gameplay.DecayTime, gameplay.BoneDecayTime);
            World.DeathConfig = death;
            World.DefaultDecayTime = death.DecayTime;
            World.DefaultBoneDecayTime = death.BoneDecayTime;
            foreach (UnitLegacy unit in World.Units) death.Apply(unit);
        }
        if (World != null)
        {
            EventBus.On(World, GameEvent.UnitDies, context =>
            {
                DropBalanceItems(context.Target);
                DropConfiguredItems(context.Target);
            });
            EventBus.On(World, GameEvent.UnitConstructFinish, context =>
                TryAutoEntangleGoldMine(context.ConstructedStructure));
            foreach (UnitLegacy unit in World.Units)
                foreach (Ability ability in unit.Abilities.Items)
                    RefreshAbilityAvailability(ability, Player(unit.PlayerId));
        }
    }

    public War3ObjectData Objects { get; }

    public Scene AudioScene => World?.SceneRef.Entity;

    public Scene CameraScene => World?.SceneRef.Entity;

    public World World { get; }

    public int ViewPlayer { get; }

    void ShowResource(UnitLegacy unit, int amount, bool lumber)
    {
        if (amount <= 0 || World?.SceneRef.Entity is not { } scene) return;
        EventSystem.Instance.Publish(scene, new War3ResourceFloating
        {
            Unit = unit,
            Amount = amount,
            Lumber = lumber,
            ViewPlayer = ViewPlayer,
        });
    }

    public PlayerState Player(int id)
    {
        Scene scene = World?.SceneRef.Entity;
        if (scene == null) throw new InvalidOperationException("player state requires an active world scene");
        PlayerState state = scene.GetChild<PlayerState>(id + 1);
        return state ?? scene.AddChildWithId<PlayerState, int>(id + 1, id);
    }

    public IEnumerable<PlayerState> AllPlayers() =>
        World?.SceneRef.Entity?.Children.Values.OfType<PlayerState>() ?? Enumerable.Empty<PlayerState>();

    public void Tick(float delta)
    {
        RefreshDestructableBlight();
        AdvanceGoldChannels(delta);
        AdvanceTimers(delta);
        StepSoundPlayback(delta);
        StepConfiguredItemStocks(delta);
        PollPlayerFoodEvents();
        StepCinematicScene(delta);
        AdvanceCineFilter(delta);
        ApplyInfiniteHeroManaCheat();
    }

}


[ChildOf(typeof(Scene))]
public sealed class PlayerState : Entity, IAwake<int>
{
    public int Number;
    public string Name;
    public int Color;
    public int Team;
    public int Controller;
    public int SlotState;
    public int StartLocation = -1;
    public int RacePreference = 1;

    public readonly Dictionary<int, int> States = new();

    public int Gold
    {
        get => States.GetValueOrDefault(1);
        set => States[1] = Math.Max(0, value);
    }

    public int Lumber
    {
        get => States.GetValueOrDefault(2);
        set => States[2] = Math.Max(0, value);
    }

    public readonly Dictionary<int, int> Tech = new();

    public readonly Dictionary<int, int> TechMaxAllowed = new();

    public readonly Dictionary<int, bool> AbilityAvailable = new();

    public readonly Dictionary<(int Other, int Type), bool> Alliances = new();

}
