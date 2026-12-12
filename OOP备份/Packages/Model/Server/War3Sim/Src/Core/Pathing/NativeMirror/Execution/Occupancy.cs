using System.Collections.Generic;
namespace ET.StandalonePathing.Execution;

using Core;



public sealed class OccupancyRecord : CellRecordTable.Record
{
    public List<(long Key, int SlotId)> Cells = new(); // 每格独立链槽，同一记录可被多个槽引用
    public List<int> SlotIds = new();       // 迁移时复用脚印链槽
    public CellPos Center;                 // 当前脚印中心
    public int SizeClass;                  // 尺寸档（脚印形状）
    public RlAgent? Agent;                 // type-0x01 记录的 `ucp` 属性目标
}
