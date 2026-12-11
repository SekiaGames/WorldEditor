using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;

// Build order owns the paid-but-not-yet-founded phase. It walks the worker to the
// snapped footprint, revalidates the site on arrival and refunds exactly once when
// movement is cancelled or the location became obstructed in the meantime.


public sealed class BuildOrder : COrder
{
    internal readonly Vec2 _point;
    internal MovementExecution _move;
    internal readonly Func<UnitLegacy,Vec2,COrder> _beginConstruction;
    internal readonly Action<UnitLegacy> _refund;
    internal readonly float _completionRadius;
    internal readonly CPathingFootprint _pathingTarget;
    internal bool _started;
    internal bool _foundationCreated;
    internal bool _refunded;
    internal bool _beginningFoundation;

    // Delay foundation creation while movable occupants leave the paid site.
    public Func<UnitLegacy,bool> FoundationReady { get; init; }
    internal int _clearanceTicks;

    public BuildOrder(Vec2 point,Func<UnitLegacy,Vec2,COrder> beginConstruction,
        Action<UnitLegacy> refund=null,float completionRadius=96f,
        CPathingFootprint pathingTarget=null)
    {
        _point=point;
        _beginConstruction=beginConstruction;
        _refund=refund;
        // EP38: 原生到达下限只有 DAT_6fb593e8 = 0.49 格(15.68 世界单位);
        // B 型谓词无地板, 自创的 32f(=1 格) 地板已删, 改与 CLrPath 同一常量。
        _completionRadius=Math.Max(CLrPath.GoalTolerance,completionRadius);
        _pathingTarget=pathingTarget;
    }

    // 闹鬼金矿: 进入通道半径即视为到位 (原版侍僧靠近后瞬移进站位环开工)。
    public float? ContactRadius { get; set; }

    // Compatibility constructor used by existing JASS/AI callers.
    public BuildOrder(Vec2 point,Func<UnitLegacy,Vec2,bool> beginConstruction)
        :this(point,(unit,location)=>beginConstruction?.Invoke(unit,location)==true
            ?new COrder(851972):null)
    {
    }

    public Vec2 Point=>_point;
    public Vec2 MovementTarget=>_move?.MovementTarget??_point;

    // Shift 连造排队后被改令/停止整链丢弃: 与中途打断同一口径, 未开工就退款。
    // 路径终点之后的直接推进: 每 20 tick 重发一次指向建造点的移动, 借执行层
    // 滑移进入接触 fringe; 距离 300 tick 无改善则判失败。
    // EP38: navGoal 用 _pathingTarget.NearestReachablePoint (而非裸 _point),
    // 让侍僧被推到 pathTex 边界外侧可达点, dist 落在 Reached 阈值内 -> 进
    // 入 BeginFoundation. 不能直接发 _point, 否则 CAbilityMove 会把侍僧
    // 推到 pathTex 边界刚好 dist > ContactRadius 处 -> 永远 Reached=false
    // -> 死循环退款。
    internal int _directPushCooldown;
    internal int _stalledTicks;
    internal float _bestDistance=float.PositiveInfinity;
    // EP38: 侍僧从金矿背面/侧面靠近后, Reached=true 但 BeginFoundation 直接
    // _point + dir*ring 把它推到嵌入山崖/树/其它侍僧物理中的位置 -> 推开 ->
    // Reached 翻转 -> 死循环退款。扫描环上 24 个候选, 取最接近入局方向
    // 且物理空闲 + 不与其它侍僧碰撞的位点; 全环都被阻塞时回退原 dir*ring。
    //
    // ContactRadius 已包含 pathTex 半边长 + 侍僧物理 + 1 pathing 格 + 8 缓冲,
    // 直接用 ring 作扫描半径, 不再外推。
    public override string ToString()=>$"建造->{_point}";
}

// Worker-side behavior after the foundation exists. Human workers remain outside
// and drive progress; Orc/Night-Elf workers are stored inside the foundation; an
// Undead summoner only plays the short summon work phase and then becomes free.


public sealed class ConstructionWorkOrder : COrder
{
    internal readonly UnitLegacy _structure;
    internal float _remaining;
    public UnitLegacy Structure=>_structure;

    public ConstructionWorkOrder(UnitLegacy structure,float releaseAfterSeconds=-1f)
    {
        _structure=structure;
        _remaining=releaseAfterSeconds;
    }
}

// A second human worker may resume an interrupted foundation.  The worker first

// reaches the footprint and only then becomes the active construction worker.

public sealed class ResumeConstructionOrder : COrder
{
    internal readonly UnitLegacy _structure;
    internal readonly float _range;
    internal readonly Func<UnitLegacy,CPathingFootprint,bool> _contactReached;
    internal CPathingFootprint _pathingTarget;
    internal MovementExecution _move;
    internal int _approachStallTicks;
    internal bool _arrived;

    public ResumeConstructionOrder(UnitLegacy worker,UnitLegacy structure,float range=0f,
        Func<UnitLegacy,CPathingFootprint,bool> contactReached=null)
    {
        _structure=structure;
        _range=Math.Max(0f,range);
        _contactReached=contactReached;
    }

    public Vec2 MovementTarget=>_move?.MovementTarget??_structure.Pos;
    public UnitLegacy Structure=>_structure;

    public override string ToString()=>"继续建造";
}
