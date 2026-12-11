using System;
namespace ET.StandalonePathing.Execution;

using Core;
using Cursor;
using Sim;

// CPoPosCl 行为面（成员运动属性组件，FA-O3 定名；字段偏移 = native 字节位）
// 本类型 = Unit 执行链的速度端点：唯一授予点 = SpeedGrant（消费支），
// 唯一清零点 = ZeroBroadcast（不消费支）⇒ 消费制速度（FA-V8 字节定案）。

[EnableClass]
public sealed class MotionHost
{
    public float PosX, PosY;        // +0x78/+0x7c（6f10cb20 settle 存点）
    public float VelX, VelY;        // +0x80/+0x84（速度向量；6f10ce30 += delta）
    public float MaxSpeed;          // +0x88（>0 才置 moving 位）
    public float Facing;            // +0x8c
    public float Speed;             // +0xc0（标量，6f11c570 直写）
    public float TurnDelta;         // +0xc4（=mirrorwrap(facing−angle)；11cd10 不读取此槽）
    public NativeAngularState Angular = new(); // +0xc8/+0xcc
    public bool AngularLinked;       // 11cf50: world+0x438 angular list
    public uint Flags40;            // [this+0x98]→obj+0x40：bit29 = moving
    public Action<uint>? MotionFlagsCommitted; // 10ce30 写 [mover+0x98]→Presence+0x40 后的记录同步
    public int NotifyCount;         // vt+0x50 通知沿计数
    public float ArrivalRadiusB0 = NativeConstants.ArrivalRadiusDefault;   // [unit+0xb0] 出厂 0.8（FA-T6；授予距离门/完成族到达档）
    public float TurnCapB8 = 0.4f; // 11b1c0 slot 0x0c: 每拍最大转角，11cfd0 读
    public float SmoothThresholdBc = 1.2f; // 11b1c0 slot 0x0c; 11cfd0 strict turn-speed gate
    public float CommandSpeedB4 = 0.75f; // 11b1c0 slot 0x0c default; later command-speed writer may replace
    public int LinkedHandle9C = -1, LinkedHandleA0 = -1; // 11d6f0(0) 清关联句柄
    public Action? MoveLinkCleared; // Host adapter's resolved view of the same +9c/+a0 identity.
    public uint OrderFlagsD8;       // 11bcb0 清 bit16，到达状态
    public NativeRelationClock? RelationClock; // 10d790 → 108da0 Signals/Queue 流
    public bool QueueClockSelected; // mover+0x14 bit31
    public NativeRelationClock.Cache RelationClockCache;

    public float ReadMotionReadout() => RelationClock is { } clock
        ? NativeRelationClock.Read(clock.Select(QueueClockSelected), RelationClockCache)
        : 0f;

    public void SyncMotionClock()
    {
        if (RelationClock is not { } clock) return;
        var stream = clock.Select(QueueClockSelected);
        RelationClockCache = new NativeRelationClock.Cache(stream.Coordinate, stream.Version);
    }

    // 10d6a0 registers the relation handle before 10d7e0 caches its stream.
    public void RegisterRelationClockDomain(bool queue)
    {
        QueueClockSelected = queue;
        SyncMotionClock();
    }

    // 11da90@da9b..db05: common mover stop before any owner event or path
    // sentinel write. Both terminal completion and 0xd0196 use arg8=1.
    public void StopAndClearMoveLink()
    {
        OrderFlagsD8 &= ~0x10000u;
        SettleAdvance();
        InstallDelta(-VelX, -VelY);
        Speed = 0f;
        TurnDelta = 0f;
        LinkedHandle9C = LinkedHandleA0 = -1;
        MoveLinkCleared?.Invoke();
    }

    // 03f870(0,0): 03eb50 brackets 11da90 with a Presence+40 counter.
    // This attack entry has zero placement budget and sends no terminal event.
    public void StopForAttack(PathCursor? cursor)
    {
        Flags40 = unchecked(Flags40 + 1);
        MotionFlagsCommitted?.Invoke(Flags40);
        try
        {
            StopAndClearMoveLink();
            if (cursor != null) DisableMemberPath(cursor);
        }
        finally
        {
            Flags40 = unchecked(Flags40 - 1);
            MotionFlagsCommitted?.Invoke(Flags40);
        }
    }

    // 11da90@db45..db72: 1152d0(path, sentinel, 0), 114f50, disable bit20.
    public static void DisableMemberPath(PathCursor cursor)
    {
        var mirror = cursor.RequestTargetMirror;
        cursor.RequestReSearch(new WorldPt(-128000f, -128000f));
        cursor.RequestTargetMirror = mirror; // 1152d0 flag=0 leaves +0x2c/+0x30
        cursor.ReleaseSearchQuota(); // 11da90@db6d: explicit 114f50 after 1152d0
        cursor.Status |= NativeConstants.CurBit20Closed;
    }

    // FUN_6f10c690 + FUN_6f11d6b0，输入已由壳虚表 +0x18 钳位和 ÷32。
    public void InstallCommandSpeedBound(float bound)
    {
        MaxSpeed = bound;
        float length = MathF.Sqrt(VelX * VelX + VelY * VelY);
        if (length > bound)
        {
            // 10c690 的超限支用 10bf30(零向量,0) 先结算，再经 10ce30
            // 对当前 +0x80/+0x84 向量按新 +0x88 上界限幅。
            SettleAdvance();
            length = MathF.Sqrt(VelX * VelX + VelY * VelY);
            if (length > bound && length > 0f)
            {
                float scale = bound / length;
                VelX *= scale;
                VelY *= scale;
            }
        }
        if (bound <= 0f) { Flags40 &= ~0x20000000u; MotionFlagsCommitted?.Invoke(Flags40); }
        CommandSpeedB4 = bound;
    }

    // FUN_6f11c570：速度安装（vel/angle 均为指针语义的值）。
    // 顺序 = 先 settle 按旧速度推进一拍（6f10bf30 前半），再重瞄准（后半）⇒ 一拍延迟。
    public void InstallVelocity(float vel, float angle)
    {
        Speed = vel;
        TurnDelta = AngleOps.MirrorWrap(Facing - angle);

        SettleAdvance();                       // FUN_6f10cb20(this, &零向量)
        float dx, dy;
        if (vel > 0f)
        {
            dx = CantPathSearchPoint.NativeAdd(
                CantPathSearchPoint.NativeMultiply(vel,
                    TrigTable.NativeCos054150(angle)), -VelX);
            dy = CantPathSearchPoint.NativeAdd(
                CantPathSearchPoint.NativeMultiply(vel,
                    TrigTable.NativeSin054150(angle)), -VelY);
        }
        else
        {
            dx = -VelX;                                // 零速支：delta = −v（清速度向量）
            dy = -VelY;
        }
        InstallDelta(dx, dy);

        if (vel <= 0f) Facing = Normalize2Pi(angle);       // 仅零速支归一 facing
    }

    // FUN_6f10ce30：vel += delta；|v|² < 2e-7 → 清零+清 bit29；
    // 否则超 MaxSpeed 时 6f10c3c0 作用于【累加后的当前速度】（传入 EDI=EBX+0x80）；
    // 6f10c3c0 把向量长度设为 max，6f054380 = 1/√x。
    public void InstallDelta(float dx, float dy)
    {
        float nx = CantPathSearchPoint.NativeAdd(VelX, dx);
        float ny = CantPathSearchPoint.NativeAdd(VelY, dy);
        float speedSq = CantPathSearchPoint.NativeAdd(
            CantPathSearchPoint.NativeMultiply(nx, nx),
            CantPathSearchPoint.NativeMultiply(ny, ny));
        if (speedSq < NativeConstants.DefaultPointEpsilon)    // DAT_6fb59468 = 2e-7
        {
            VelX = 0f; VelY = 0f;
            Flags40 &= ~0x20000000u;
            MotionFlagsCommitted?.Invoke(Flags40);
            NotifyCount++;                     // 10ced9..10cee3: zero branch also reaches notify
            return;
        }
        float length = CantPathSearchPoint.NativeSqrt(speedSq);
        if (length > MaxSpeed)
        {
            if (length > 0f)
            {
                float k = CantPathSearchPoint.NativeMultiply(MaxSpeed,
                    CantPathSearchPoint.NativeDivide(1f, length));
                nx = CantPathSearchPoint.NativeMultiply(nx, k);
                ny = CantPathSearchPoint.NativeMultiply(ny, k);
            }
        }
        VelX = nx; VelY = ny;
        if (MaxSpeed > 0f) Flags40 |= 0x20000000u;
        else Flags40 &= ~0x20000000u;
        MotionFlagsCommitted?.Invoke(Flags40);
        NotifyCount++;                                 // vt+0x50 通知沿
    }

    // FUN_6f10cb20：pos += vel·s + delta(=0)。s = 6f10d790 读算子 =
    // 命令流子上下文（ctx "Signals"/"Queue"，[agent+0x14] bit31 选）坐标累加器 − 主机缓存
    // （EP-X2 定案：版本项 vel48·Δver 结构性死码——流 +0x44/+0x48 全库零运行期写者；
    // 流每有效拍累加一个 BSS 配置幅值 ⇒ s ≈ 每有效拍 1.0，settle ≈ pos += vel）。
    // 10cb20 contains no legality branch before writing the settled point.
    public Action<WorldPt>? PositionCommitted; // 10cb20 写点之后的 10cc20/10cce0 空间登记入口

    // 10d790→03ebf0：native-clock mode uses the relation-stream readout;
    // the default independent fixture keeps its existing one-tick scale.
    public WorldPt PredictedPosition()
    {
        if (RelationClock == null) return new(PosX + VelX, PosY + VelY);
        float readout = ReadMotionReadout();
        return new WorldPt(
            CantPathSearchPoint.NativeAdd(PosX,
                CantPathSearchPoint.NativeMultiply(VelX, readout)),
            CantPathSearchPoint.NativeAdd(PosY,
                CantPathSearchPoint.NativeMultiply(VelY, readout)));
    }

    public void SettleAdvance()
    {
        var predicted = PredictedPosition();
        float nx = predicted.X, ny = predicted.Y;
        PosX = nx;
        PosY = ny;
        SyncMotionClock();
        PositionCommitted?.Invoke(new WorldPt(nx, ny));
    }

    // 6f11c570 尾部（零速支）：|angle| ≥ 2π → 6f053df0 取模；<0 → +2π ⇒ [0,2π)
    public static float Normalize2Pi(float angle)
    {
        return CantPathSearchPoint.NativeNormalize2Pi(angle);
    }

    // 贴合钳位：距 wp 不足 minDist 时沿径向推回（步进门失败支，停在接触带不越入）
    public void ClampToward(WorldPt wp, float minDist)
    {
        float dx = PosX - wp.X, dy = PosY - wp.Y;
        float d = MathF.Sqrt(dx * dx + dy * dy);
        if (d >= minDist || d < 1e-6f) return;
        PosX = wp.X + dx / d * minDist;
        PosY = wp.Y + dy / d * minDist;
    }

}

