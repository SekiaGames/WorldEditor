using System;
namespace ET.StandalonePathing.Core;

using System.Buffers.Binary;

// FUN_6f1ae7e0 (seed) + FUN_6f199400 (advance) + FUN_6f1b8590 (bounded draw).
// The table is Game.dll's 256 bytes at 0x6f964e48. This generator has two
// 32-bit state words; it is not the 624-word MT19937 described in an early audit.

[ET.EnableClass]
public sealed class NativeRng
    {
    [StaticField]
    private static readonly byte[] Table = Convert.FromHexString(
        "8e142799fdaac708d5e63e1ff6bb55da" +
        "75a04a6ae8bd97ffde9bbc9f818aa146" +
        "6e0be363767a6c5d88d369cac347b925" +
        "83aba23fa6417cbae5ac95017ecf09c1" +
        "d96270718ddb05022487ef54c6d43730" +
        "d01bcb7bb8e4d8ec49ceaddc13a994c4" +
        "8f39ae0d1852dd0e78faf58558d2af6d" +
        "a4b2533b51a550befc2df411489816f1" +
        "86df3d665e442e2f36076b178b294cb6" +
        "e2895fe7cda721e14dc965edfeee9c23" +
        "337db7049e9a2a40b3105bf382771c92" +
        "204e1e572272068c672c73fb59c20abf" +
        "795cf90c281a126874341942b1c084f8" +
        "38f0159d60f23a6fb490eb911d7f3561" +
        "5a320356a3c52b93800f4b43f7a8e03c" +
        "96d16426d745cc4fc8b0e9b500d631ea");

    public uint State0 { get; private set; }
    public uint State1 { get; private set; }

    public NativeRng(uint seed)
    {
        State0 = seed;
        uint q59 = HighMul(seed, 0x22b63cbfu) >> 3;
        uint q61 = HighMul(seed, 0x4325c53fu) >> 4;
        uint high53 = HighMul(seed, 0x3521cfb3u);
        uint q53 = unchecked(((seed - high53) >> 1) + high53) >> 5;
        uint qLast = HighMul(seed, 0xae4c415du) >> 5;
        State1 = unchecked(((seed - q59 * 59u) << 10)
            | ((seed - q61 * 61u) << 2)
            | ((seed - q53 * 53u) << 18)
            | ((seed + qLast * 17u) << 26));
    }

    private static uint HighMul(uint a, uint b) => (uint)(((ulong)a * b) >> 32);
    private static uint Rol(uint x, int n) => (x << n) | (x >> (32 - n));
    private static uint Word(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(Table.AsSpan(offset, 4));

    public uint NextUInt()
    {
        uint packed = State1;
        int a = (int)((packed >> 24) & 0xff) - 4;
        int b = (int)((packed >> 16) & 0xff) - 12;
        int c = (int)((packed >> 8) & 0xff) - 24;
        int d = (int)(packed & 0xff) - 28;
        if (a < 0) a += 0xbc;
        if (b < 0) b += 0xd4;
        if (c < 0) c += 0xec;
        if (d < 0) d += 0xf4;
        State0 = unchecked(State0 + (Rol(Word(a), 1) ^ Rol(Word(b), 2)
            ^ Rol(Word(c), 3) ^ Word(d)));
        State1 = (uint)((a << 24) | (b << 16) | (c << 8) | d);
        return State0;
    }

    public float NextUnit()
    {
        uint bits = (NextUInt() & 0x7fffffu) | 0x3f800000u;
        return BitConverter.Int32BitsToSingle((int)bits) - 1f;
    }

    public int Next(int upperExclusive)
    {
        if (upperExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(upperExclusive));
        return (int)(NextUnit() * upperExclusive);
    }

    // 1ce740 with one die: high 32 bits of unsigned draw * number of sides.
    // 8a3180/678540 uses this integer path, not the low-23-bit NextUnit path.
    // Callers own stream identity and skip the draw for singleton target pools.
    public int NextDie(int sides)
    {
        if(sides<=0)throw new ArgumentOutOfRangeException(nameof(sides));
        return (int)(((ulong)NextUInt()*(uint)sides)>>32);
    }
}
