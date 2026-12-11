using MemoryPack;

namespace ET
{
    [Message(Opcode.War3BuildQuery)]
    [MemoryPackable]
    public partial class C2M_War3BuildQuery : MessageObject, IMessage
    {
        [MemoryPackOrder(0)] public int QueryId { get; set; }
        [MemoryPackOrder(1)] public string Rawcode { get; set; } = "";
        [MemoryPackOrder(2)] public float X { get; set; }
        [MemoryPackOrder(3)] public float Y { get; set; }
        [MemoryPackOrder(4)] public float Z { get; set; }
        [MemoryPackOrder(5)] public long SourceUnitId { get; set; }
        [MemoryPackOrder(6)] public bool ItemBuild { get; set; }
        [MemoryPackOrder(7)] public bool FindNearest { get; set; }
        [MemoryPackOrder(8)] public long PlayerId { get; set; } = -1;

        public static C2M_War3BuildQuery Create(bool isFromPool = false) =>
            ObjectPool.Fetch<C2M_War3BuildQuery>(isFromPool);

        public override void Dispose() => ObjectPool.Recycle(this);
    }

    [Message(Opcode.War3BuildQueryReply)]
    [MemoryPackable]
    public partial class M2C_War3BuildQuery : MessageObject, IMessage
    {
        [MemoryPackOrder(0)] public int QueryId { get; set; }
        [MemoryPackOrder(1)] public string Rawcode { get; set; } = "";
        [MemoryPackOrder(2)] public bool HasPoint { get; set; }
        [MemoryPackOrder(3)] public bool Valid { get; set; }
        [MemoryPackOrder(4)] public float X { get; set; }
        [MemoryPackOrder(5)] public float Y { get; set; }
        [MemoryPackOrder(6)] public float Z { get; set; }

        public static M2C_War3BuildQuery Create(bool isFromPool = false) =>
            ObjectPool.Fetch<M2C_War3BuildQuery>(isFromPool);

        public override void Dispose() => ObjectPool.Recycle(this);
    }
}
