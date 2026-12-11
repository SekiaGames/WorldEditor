using System;
using System.Collections.Generic;
namespace ET.StandalonePathing.Execution;

using Sim;
using System.Numerics;

// 108da0 selects Signals/Queue; 1095f0 reads the selected stream against
// the mover's +0x70/+0x74 cache. Registered 0x40090092/94 callbacks
// drive 036fb0 through separate domain wrappers; request-node creation
// only schedules future callbacks (EP424).

[EnableClass]
public sealed class NativeRelationClock
{
    public const uint SignalEventId = 0x40090092;
    public const uint QueueEventId = 0x40090094;

    public readonly struct Event
    {
        public readonly uint Id;
        public readonly float Delta;

        public Event(uint Id, float Delta)
        {
            this.Id = Id;
            this.Delta = Delta;
        }
    }

    public Stream Signals;
    public Stream Queue;
    private readonly PriorityQueue<Timer, (float Coordinate, uint Serial)> _signalsTimers =
        new(TimerPriorityComparer.Instance);
    private readonly PriorityQueue<Timer, (float Coordinate, uint Serial)> _queueTimers =
        new(TimerPriorityComparer.Instance);

    public NativeRelationClock()
    {
        Signals.Period = 300f;
        Queue.Period = 300f;
    }

    public struct Stream
    {
        public float Coordinate; // +0x40
        public int Version;       // +0x44
        public float Period;      // +0x48
        public bool Paused;       // +0x4c bit0
        public uint RequestSerial; // +0x50, shared by all agents on this stream
    }

    public readonly struct Cache
    {
        public readonly float Coordinate;
        public readonly int Version;

        public Cache(float Coordinate, int Version)
        {
            this.Coordinate = Coordinate;
            this.Version = Version;
        }
    }

    // 10aa60 stores a request node in the stream heap; 0351a0 dispatches it.

    [ET.EnableClass]
    public sealed class Timer
    {
        internal Timer(float coordinate, float repeatDelay, bool recurring, uint serial,
            Action callback)
        {
            Coordinate = coordinate;
            RepeatDelay = repeatDelay;
            Recurring = recurring;
            Serial = serial;
            Callback = callback;
        }

        public float Coordinate { get; internal set; }
        public float RepeatDelay { get; }
        public bool Recurring { get; internal set; }
        public uint Serial { get; }
        internal Action Callback { get; }
        internal Action? Dispatching { get; set; }
        internal Action? Rearmed { get; set; }
        internal Action? Retired { get; set; }
        public bool Released { get; private set; } // node+0x10 bit16
        public void Release() => Released = true;
    }
    private readonly struct TimerPriorityComparer : IComparer<(float Coordinate, uint Serial)>
    {
        [StaticField]
        public static readonly TimerPriorityComparer Instance = new();

        public int Compare((float Coordinate, uint Serial) a,
            (float Coordinate, uint Serial) b)
        {
            // 0321e0 compares coordinates, then insertion serial on equality.
            if (a.Coordinate < b.Coordinate) return -1;
            if (a.Coordinate > b.Coordinate) return 1;
            return a.Serial.CompareTo(b.Serial);
        }
    }

    public Stream Select(bool queue) => queue ? Queue : Signals;

    // 30ada0 invokes registered callbacks synchronously in producer order.
    // Event 93 changes presentation state, not either relation stream.
    public bool ApplyEvent(in Event delivered,
        bool queueContextSuppressed = false)
    {
        if (delivered.Id == SignalEventId)
            Advance(queue: false, delivered.Delta);
        else if (delivered.Id == QueueEventId)
        {
            if (!queueContextSuppressed) Advance(queue: true, delivered.Delta);
        }
        else return false;
        return true;
    }

    public Timer Schedule(bool queue, float coordinate, Action callback)
        => ScheduleCore(queue, coordinate, 0f, false, callback);

    public Timer ScheduleRecurring(bool queue, float coordinate, float repeatDelay,
        Action callback) => ScheduleCore(queue, coordinate, repeatDelay, true, callback);

    internal Timer ScheduleRequest(bool queue, float coordinate, float delay,
        bool recurring, Action callback)
        => ScheduleCore(queue, coordinate, delay, recurring, callback);

    private Timer ScheduleCore(bool queue, float coordinate, float repeatDelay,
        bool recurring,
        Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var stream = Select(queue);
        uint serial = unchecked(stream.RequestSerial + 1);
        stream.RequestSerial = serial;
        if (queue) Queue = stream;
        else Signals = stream;
        var timer = new Timer(coordinate, repeatDelay, recurring, serial, callback);
        (queue ? _queueTimers : _signalsTimers).Enqueue(timer,
            (coordinate, serial));
        return timer;
    }

    public int Pending(bool queue) => (queue ? _queueTimers : _signalsTimers).Count;

    private void DispatchDue(bool queue, float target)
    {
        var timers = queue ? _queueTimers : _signalsTimers;
        while (timers.TryPeek(out var timer, out _) && target >= timer.Coordinate)
        {
            timers.Dequeue();
            var stream = Select(queue);
            stream.Coordinate = timer.Coordinate;
            if (queue) Queue = stream;
            else Signals = stream;
            timer.Dispatching?.Invoke();
            try
            {
                if (!timer.Released) timer.Callback();
            }
            finally
            {
                if (timer.Recurring && !timer.Released)
                {
                    timer.Coordinate = CantPathSearchPoint.NativeAdd(
                        timer.Coordinate, timer.RepeatDelay);
                    timers.Enqueue(timer, (timer.Coordinate, timer.Serial));
                    timer.Rearmed?.Invoke();
                }
                else timer.Retired?.Invoke();
                stream = Select(queue);
                stream.Coordinate = target;
                if (queue) Queue = stream;
                else Signals = stream;
            }
        }
    }

    // 036fb0: the world scheduler advances the selected stream. The host
    // decides when to call this; request-node insertion does not do so.
    public void Advance(bool queue, float delta)
    {
        var stream = Select(queue);
        if (stream.Paused) return;
        float next = CantPathSearchPoint.NativeAdd(stream.Coordinate, delta);
        if (stream.Period > next)
        {
            stream.Coordinate = next;
            if (queue) Queue = stream;
            else Signals = stream;
            DispatchDue(queue, next);
        }
        else
        {
            float remainder = CantPathSearchPoint.NativeAdd(next, -stream.Period);
            float fromZero = CantPathSearchPoint.NativeAdd(remainder, -0f);
            if (MathF.Abs(fromZero) < 8.000000093488779e-7f) remainder = 0f;
            stream.Coordinate = stream.Period;
            if (queue) Queue = stream;
            else Signals = stream;
            DispatchDue(queue, stream.Period);
            stream = Select(queue);
            stream.Version = unchecked(stream.Version + 1); // 035010
            stream.Coordinate = remainder;
            if (queue) Queue = stream;
            else Signals = stream;
            DispatchDue(queue, remainder);
        }
    }

    public static float Read(Stream current, Cache cached)
    {
        float elapsed = CantPathSearchPoint.NativeAdd(current.Coordinate,
            -cached.Coordinate);
        if (MathF.Abs(elapsed) < 1e-4f) elapsed = 0f;
        if (current.Version != cached.Version)
        {
            int delta = unchecked(current.Version - cached.Version);
            elapsed = CantPathSearchPoint.NativeAdd(elapsed,
                CantPathSearchPoint.NativeMultiply(current.Period,
                    NativeIntToFloat(delta)));
        }
        return elapsed;
    }

    // 053b90 normalizes the signed integer mantissa and discards low bits.
    // Unlike a C# float cast, 2^24+3 becomes 2^24+2 rather than 2^24+4.
    public static float NativeIntToFloat(int value)
    {
        if (value == 0) return 0f;
        uint sign = (uint)value & 0x80000000u;
        uint magnitude = value < 0 ? unchecked((uint)(-(long)value)) : (uint)value;
        int highest = 31 - BitOperations.LeadingZeroCount(magnitude);
        uint normalized = highest >= 23
            ? magnitude >> (highest - 23)
            : magnitude << (23 - highest);
        uint bits = sign | (uint)(highest + 127) << 23 | (normalized & 0x7fffffu);
        return BitConverter.UInt32BitsToSingle(bits);
    }
}
