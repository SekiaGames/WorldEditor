using System;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public static class OrdersAndItems
    {
        public static int AdjustGold(int raw, int foodUsed, War3GameplayConfig? config = null) =>
            raw <= 0 ? 0 : (config ?? War3GameplayConfig.Default).GoldAfterUpkeep(raw, foodUsed);

        
        public static bool HasRoom(int carried, int capacity, int incoming) =>
            capacity - carried >= incoming;

        public static int Overflow(int carried, int capacity, int incoming) =>
            Math.Max(0, carried + incoming - capacity);
    }

    public readonly struct HarvestSpec
    {
        public readonly int PerSwing;
        public readonly int Capacity;
        public readonly int GoldPerTrip;
        public readonly float Interval;
        public readonly float Radius;

        public HarvestSpec(int PerSwing, int Capacity, int GoldPerTrip, float Interval,
            float Radius)
        {
            this.PerSwing = PerSwing;
            this.Capacity = Capacity;
            this.GoldPerTrip = GoldPerTrip;
            this.Interval = Interval;
            this.Radius = Radius;
        }

        public int SwingsPerTrip => PerSwing <= 0 ? 0 : Math.Max(1, (Capacity + PerSwing - 1) / PerSwing);
        public float TripSeconds => SwingsPerTrip * Interval;
    }

    public static class Harvest
    {
        public static HarvestSpec Spec(int dataA, int dataB, int dataC, float dur, float area) =>
            new(Math.Max(0, dataA), Math.Max(1, dataB), Math.Max(0, dataC),
                MathF.Max(0.01f, dur), MathF.Max(0f, area));

        public static int Take(int capacity, int carried, int available)
        {
            int room = Math.Max(0, capacity - carried);
            return Math.Min(room, Math.Max(0, available));
        }

        public static int ChopAmount(int perSwing, int carried, int capacity) =>
            Math.Max(0, Math.Min(perSwing, capacity - carried));

        public static bool CanHarvestGold(bool typeCanGather, bool typeIsWorker) => typeCanGather && typeIsWorker;

        public static int RemainingTrips(int mineGold, int goldPerTrip) =>
            goldPerTrip <= 0 ? 0 : (mineGold + goldPerTrip - 1) / goldPerTrip;
    }

}
