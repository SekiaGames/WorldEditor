using System.Collections.Generic;
using MemoryPack;

namespace ET
{

    [MemoryPackable]
    public partial struct War3UnitPathInfo
    {
        [MemoryPackOrder(0)]
        public int UnitId { get; set; }

        [MemoryPackOrder(1)]
        public float Speed { get; set; }

        [MemoryPackOrder(2)]
        public List<float> Points { get; set; }
    }

    [Message(Opcode.War3UnitPath)]
    [MemoryPackable]
    public partial class M2C_War3UnitPath : MessageObject, IMessage
    {
        public static M2C_War3UnitPath Create(bool isFromPool = false)
        {
            return ObjectPool.Fetch<M2C_War3UnitPath>(isFromPool);
        }

        [MemoryPackOrder(0)]
        public List<War3UnitPathInfo> Paths { get; set; }

        [MemoryPackOrder(1)]
        public List<int> Finished { get; set; }
    }
}
