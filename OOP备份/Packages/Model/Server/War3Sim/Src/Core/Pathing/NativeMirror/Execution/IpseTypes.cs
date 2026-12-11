using System;
namespace ET.StandalonePathing.Execution;

using Core;
using Sim;

// 10aa60 request node: coordinate+4, delay+8, flags+0x10, serial+0x14.
// The relation stream, not this node, owns +0x40/+0x44.

[ET.EnableClass]
public sealed class PoPoint
    {
    public const int FlagReleased = 0x10000;   // bit16 释放标记（6f109e40/6f109ef0）
    public const int FlagType1 = 0x1;          // [agent+0x4e]&1 → 新点 |=1
    public const int FlagQueued = 0x20000;     // bit17, cleared before callback

    public float X;                            // request+4 coordinate
    public float Delay;                        // request+8 recurrence delay
    public uint Serial;                        // request+0x14
    public uint Payload;                       // request+0x1c, forwarded in ^sig
    public int Flags;                          // +0x10
    public PoPoint Next;                       // 池空闲链
    public NativeRelationClock.Timer Timer;

    public bool Released => (Flags & FlagReleased) != 0;
}

// 10af00/10ace0/10ade0 build the same ^rel/^sig envelope. Self delivery
// uses no source pointer; the +0x30/+0x40 recipients receive this agent.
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

// 池 —— FUN_6f10aa60：空闲链 [this+0x38] / 计数 [this+0x3c]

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
    public bool HolderSelectBit31;           // [agent+0x14] bit31 selects stream

    public PoPoint PointSlot;                // +0x1c 当前点
    public float CacheX;                     // +0x70 stream-coordinate cache
    public int CacheVersion;                 // +0x74 stream-version cache

    public int Flags4c;                      // +0x4c（bit17/bit18 释放钩）
    // +0x4e bit0 is bit16 of the +0x4c word, not a separate field.
    public bool Flag4eBit0
    {
        get => (Flags4c & 0x10000) != 0;
        set
        {
            if (value) Flags4c |= 0x10000;
            else Flags4c &= ~0x10000;
        }
    }
    public NativeRelationClock RelationClock;
    public PrRelation SignalReceiver30; // +0x30, owner bit 0x100
    public PrRelation SignalReceiver40; // +0x40, owner bit 0x200
    public Action<RelationSignalMessage> SignalReceived; // self vt+0x20, bit 0x400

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
        // 10ac50 sends self, +0x30, +0x40 in that order. A receiver may
        // replace the current node before the final one-shot release check.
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

    // FUN_6f109ef0：释放当前点（成对释放钩 bit17/bit18 留接点）
    public void ReleasePoint()
    {
        if (PointSlot == null) return;
        PointSlot.Flags |= PoPoint.FlagReleased;
        PointSlot.Timer?.Release();
        PointSlot = null;
        if ((Flags4c & 0x40000) != 0) { /* FUN_6f10afe0 接点 */ }
        if ((Flags4c & 0x20000) != 0) { /* FUN_6f10af80 接点 */ }
    }

}

// CRlAgent —— FA-L6 / FA-N1 字段表（偏移注释 = native 字节位）
// 簇属主的最小数据面（原 Cluster 镜像类已删除，保留判活/同簇判定所需字段）。


public sealed class RlAgent : PrRelation
{
    public RlAgent Blocker;                  // +0xa8/+0xac 阻塞者（解析后）
    public int BlockReason;                  // +0x94（单调 max，4 / 0x14）
    public float PosX, PosY;                 // +0x80/+0x84
    public float VelX, VelY;                 // +0x80/+0x84 速度向量镜像（EP-X3：BlockerScan 仲裁输入）
    public int BlockerRefNibble;             // [other+0xa8]→+0x8a&0xf（处置仲裁输入）
    public int ClassNibble => ClassNibbleRaw & 0xf;   // +0x8a & 0xf
    public int ClassNibbleRaw;               // +0x8a
    public float OwnerDist;                  // +0x90（组 max 聚合输入）

    // FUN_6f1147c0：阻塞登记（身份对拷贝 + 原因码单调 max）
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

