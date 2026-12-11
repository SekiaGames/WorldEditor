using System.Collections.Generic;
namespace ET.StandalonePathing.Execution;

using Core;

// 单位脚印占位登记 —— 6f11b350→6f11b410→6f0f6940 判定门的登记侧。
// 每个单位把当前脚印（type-0x01 记录）挂进基础查询栅格记录链；步进/搜索探针遇异簇记录 = 阻挡。
// 10cce0 的 Presence-B 四档矩形由 NativePresenceGeometry 生成；
// 10cc20 的另一套空间矩形及两套记录的完整生命周期仍需单独对位。
// 当前独立适配层按 OwnerStamp 豁免同簇记录；原版 0f5230 用 A/B 通道掩码匹配，
// 高字节与查询高位相交是地形阻挡（批 28 勘误），不是同簇豁免。
// 保留 OwnerStamp 作为现有簇装配/出生叠加的兼容逻辑，待生产 Presence 全链对位。


public sealed class OccupancyRecord : CellRecordTable.Record
{
    public List<(long Key, int SlotId)> Cells = new(); // 每格独立链槽，同一记录可被多个槽引用
    public List<int> SlotIds = new();       // 迁移时复用脚印链槽
    public CellPos Center;                 // 当前脚印中心
    public int SizeClass;                  // 尺寸档（脚印形状）
    public RlAgent? Agent;                 // type-0x01 记录的 `ucp` 属性目标
}
