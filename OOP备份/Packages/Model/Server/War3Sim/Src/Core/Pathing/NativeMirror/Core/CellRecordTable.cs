using System;
using System.Collections.Generic;
using ET.StandalonePathing.Execution;
namespace ET.StandalonePathing.Core;

// FA-B2.2 记录链槽表：槽 = {dword0=(type<<24)|next24, ptr}；0xffffff = 链尾。
[ChildOf]
[EnableMethod]
public sealed class CellRecordTable : Entity, IAwake
{

[EnableClass]

    public class Record                 // 派生：OccupancyRecord（占位登记）
    {
        public NativeWorldRectangle Bounds1c = NativeWorldRectangle.Empty;
        public uint Mask34;
        public byte Visited37
        {
            get => (byte)(Mask34 >> 24);
            set => Mask34 = (Mask34 & 0x00FFFFFFu) | ((uint)value << 24);
        }
        public int Stamp38;
        public int RefCount3c;
        public uint State40;
        public int OwnerStamp = -1; // 占位登记属主簇戳（同簇豁免键；非占位记录 = -1）
        public object Owner;     // 占位登记属主（诊断/身份）（0x8fffffff / 0x60000000 两视图）
        public bool IsOccupancy;
        public List<(long Key, int SlotId)> Cells;
        public List<int> SlotIds;
        public CellPos Center;
        public int SizeClass;
        EntityRef<RlAgent> _agentRef;
        public RlAgent Agent
        {
            get => _agentRef.Entity;
            set => _agentRef = value;
        }
    }

    public struct Slot
    {
        public uint Dword0;      // (type<<24)|next24
        public Record Ptr;
    }

    private Slot[] _slots = new Slot[64];
    public int Count;

    public int Alloc(byte type, Record rec)
    {
        if (Count == _slots.Length) Array.Resize(ref _slots, Count * 2);
        _slots[Count] = new Slot { Dword0 = (uint)(type << 24) | 0xFFFFFFu, Ptr = rec };
        return Count++;
    }

    public ref Slot Get(int id) => ref _slots[id];
}

[EntitySystemOf(typeof(CellRecordTable))]
public static partial class CellRecordTableSystem
{
    [EntitySystem]
    private static void Awake(this CellRecordTable self)
    {
    }
}
