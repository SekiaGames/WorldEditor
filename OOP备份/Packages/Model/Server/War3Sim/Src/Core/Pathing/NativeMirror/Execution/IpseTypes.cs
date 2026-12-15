using System;
namespace ET.StandalonePathing.Execution;

using Core;
using Sim;


[ET.EnableClass]
public sealed class PoPoint
    {
    public const int FlagReleased = 0x10000;   // bit16 释放标记（6f109e40/6f109ef0）
    public const int FlagType1 = 0x1;
    public const int FlagQueued = 0x20000;     // bit17, cleared before callback

    public float X;                            // request+4 coordinate
    public float Delay;                        // request+8 recurrence delay
    public uint Serial;
    public uint Payload;
    public int Flags;
    public PoPoint Next;                       // 池空闲链
    public NativeRelationClockTimer Timer;

    public bool Released => (Flags & FlagReleased) != 0;
}

public readonly struct RelationSignalMessage
{
    public readonly PrRelation Source;
    public readonly uint Channel;
    public readonly uint Payload;

    public RelationSignalMessage(PrRelation Source, uint Channel, uint Payload)
    {
        this.Source = Source;
        this.Channel = Channel;
        this.Payload = Payload;
    }

    public const uint RelationTag = 0x5e72656c;
    public const uint SignalTag = 0x5e736967;
}


[ET.EnableClass]
public sealed class PoPointPool
    {
    private PoPoint _free;
    public int AllocCount;

    public PoPoint Alloc()
    {
        PoPoint p = _free;
        if (p == null) p = new PoPoint();
        else _free = p.Next;
        AllocCount++;
        p.Next = null;
        return p;
    }

    public void Free(PoPoint p)
    {
        p.Next = _free;
        _free = p;
        AllocCount--;
    }
}

[EnableClass]
// CPrRelation base shared by CRlAgent and relation property receivers.

public class PrRelation
{
    public bool HolderSelectBit31;

    public PoPoint PointSlot;
    public float CacheX;
    public int CacheVersion;

    public int Flags4c;
    public bool Flag4eBit0
    {
        get => (Flags4c & 0x10000) != 0;
        set
        {
            if (value) Flags4c |= 0x10000;
            else Flags4c &= ~0x10000;
        }
    }
    EntityRef<NativeRelationClock> _relationClock;
    public NativeRelationClock RelationClock
    {
        get => _relationClock.Entity;
        set => _relationClock = value;
    }
    public PrRelation SignalReceiver30;
    public PrRelation SignalReceiver40;
    public Action<RelationSignalMessage> SignalReceived;

    public virtual void ReceiveRelationSignal(RelationSignalMessage message)
        => SignalReceived?.Invoke(message);

    // 109e40 → 10aa60: replace the current request without advancing the
    // stream coordinate. Native-clock mode inserts it into the stream heap.
    public void AssignPoint(PoPointPool pool, float amount, uint payload = 0)
    {
        if (PointSlot != null)
        {
            PointSlot.Flags |= PoPoint.FlagReleased;
            PointSlot.Timer?.Release();
        }
        var p = pool.Alloc();
        p.X = amount;
        p.Delay = amount;
        p.Serial = 0;
        p.Payload = payload;
        p.Flags = Flag4eBit0 ? PoPoint.FlagType1 : 0;
        p.Timer = null;
        PointSlot = p;
        if (RelationClock is not { } clock) return;

        bool queue = HolderSelectBit31;
        float minDelay = BitConverter.UInt32BitsToSingle(0x38d1b717u);
        float delay = minDelay > amount ? minDelay : amount;
        p.Delay = delay;
        p.X = CantPathSearchPoint.NativeAdd(clock.Select(queue).Coordinate, delay);
        p.Flags |= PoPoint.FlagQueued;
        p.Timer = clock.ScheduleRequest(queue, p.X, delay, Flag4eBit0,
            () => OnPointDue(p));
        p.Serial = p.Timer.Serial;
        p.Timer.Dispatching = () => p.Flags &= ~PoPoint.FlagQueued;
        p.Timer.Rearmed = () =>
        {
            p.X = p.Timer.Coordinate;
            p.Flags |= PoPoint.FlagQueued;
        };
        p.Timer.Retired = () => pool.Free(p);
    }

    private void OnPointDue(PoPoint point)
    {
        Flags4c |= 0x800000;
        try
        {
            uint payload = point.Payload;
            if ((Flags4c & 0x400) != 0)
                ReceiveRelationSignal(new RelationSignalMessage(null, 0, payload));
            if ((Flags4c & 0x100) != 0)
                SignalReceiver30?.ReceiveRelationSignal(
                    new RelationSignalMessage(this, 0, payload));
            if ((Flags4c & 0x200) != 0)
                SignalReceiver40?.ReceiveRelationSignal(
                    new RelationSignalMessage(this, 1, payload));
            if (ReferenceEquals(PointSlot, point)
                && (point.Flags & PoPoint.FlagType1) == 0)
                ReleasePoint();
        }
        finally
        {
            // 037190 tests node bit0 after the callback, so a subscriber may
            // change whether this very node is rearmed.
            if (point.Timer != null)
                point.Timer.Recurring = (point.Flags & PoPoint.FlagType1) != 0;
            Flags4c &= ~0x800000;
        }
    }

    public void ReleasePoint()
    {
        if (PointSlot == null) return;
        PointSlot.Flags |= PoPoint.FlagReleased;
        PointSlot.Timer?.Release();
        PointSlot = null;
        if ((Flags4c & 0x40000) != 0) { }
        if ((Flags4c & 0x20000) != 0) { }
    }

}

// CRlAgent —— FA-L6 / FA-N1 字段表（偏移注释 = native 字节位）
// 簇属主的最小数据面（原 Cluster 镜像类已删除，保留判活/同簇判定所需字段）。


public sealed class RlAgent : PrRelation
{
    public RlAgent Blocker;
    public int BlockReason;
    public float PosX, PosY;
    public float VelX, VelY;
    public int BlockerRefNibble;
    public int ClassNibble => ClassNibbleRaw & 0xf;
    public int ClassNibbleRaw;
    public float OwnerDist;

    public void SetBlocker(RlAgent other, int code)
    {
        Blocker = other;
        if (code > BlockReason) BlockReason = code;
    }

    public void ClearBlocker()
    {
        Blocker = null;
        BlockReason = 0;
    }
}

