﻿namespace ET.OpenWC3;

// OpenWC3 命令生命周期诊断 id。注意：Game.dll 的 unit+0x240/+0x244
// 是一对**句柄 dword**（[单位+0x54] 所指对象的 [+8]/[+0xc] 经 FUN_6f037350
// 存活解引用），-1 = 无指涉；见 EP144 P9。不是坐标，也不是请求目标 X/Y。


public sealed partial class UnitLegacy
{
    public object OrderCommandIdentity { get; internal set; }
    // 当前空间 MovementRequest 的兼容诊断 id，-1 = 没有活动群组命令。
    // 同一个 MovementGroup 可按 FUN_6f117f00 的 40-unit 邻域拆成多个请求。
    public int MoveReqId { get; internal set; } = -1;
    // EP144: 原生收人键 FUN_6f5dd3d0 的身份段用上面那对句柄，**不是目标格**。
    // 这两个字段只是本轮 C# 的近似（缺口见 EP145 §C# 对照），保留供诊断。
    internal int MoveReqCellX { get; set; } = -1;
    internal int MoveReqCellY { get; set; } = -1;

    // 原生的让路不会给挡路者一个临时侧移目标 (见 CMoveReq 注释), 所以没有"正在让路"这个状态。
    internal void ClearYieldTarget()
    {
        MoveReqId = -1;
        MoveReqCellX = -1;
        MoveReqCellY = -1;
    }
}
