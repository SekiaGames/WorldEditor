using System;
namespace ET.StandalonePathing.Core;

using ET.StandalonePathing.Sim;

// Original script random globals and FUN_6f675fe0's 45 simulation streams.

[ET.EnableClass]
public sealed class NativeScriptRandom
    {
    readonly NativeRng[] _streams = new NativeRng[45];
    public NativeRng Global { get; private set; }
    public NativeScriptRandom(uint seed) => Reseed(seed);
    public void Reseed(uint seed)
    {
        Global = new NativeRng(seed);
        var distributor = new NativeRng(Global.NextUInt());
        for (int i = 0; i < _streams.Length; i++)
            _streams[i] = new NativeRng(distributor.NextUInt());
    }
    public NativeRng Stream(int index) => _streams[index];
    public int GetInteger(int first, int second)
    {
        if (first == second) return first;
        uint width = unchecked((uint)(first > second ? first - second : second - first) + 1u);
        uint offset = (uint)(((ulong)Global.NextUInt() * width) >> 32);
        return unchecked(first + (int)offset);
    }
    public float GetReal(float first, float second)
    {
        float delta = CantPathSearchPoint.NativeAdd(second, -first);
        if (MathF.Abs(delta) < BitConverter.UInt32BitsToSingle(0x3456bf95)) return first;
        float width = first > second ? CantPathSearchPoint.NativeAdd(first, -second) : delta;
        float fraction = CantPathSearchPoint.NativeAdd(
            BitConverter.UInt32BitsToSingle((Global.NextUInt() & 0x7fffff) | 0x3f800000), -1f);
        return CantPathSearchPoint.NativeAdd(first, CantPathSearchPoint.NativeMultiply(width, fraction));
    }
}
