using System;
namespace ET.StandalonePathing.Abilities;

using Core;
using Execution;
using Orders;
using Sim;
using Unit;



public partial class CAbilityAttack
{
    public FloatMini GuardDistance278, GuardX2a8, GuardY2b0;

    // 40f760: truncate RootAngle, take its signed remainder, convert to radians.
    public static float RootAngle40f760(float configuredDegrees) =>
        CantPathSearchPoint.NativeMultiply(
            NativeRelationClock.NativeIntToFloat(NativeSoftFloat.Truncate(configuredDegrees) % 360),
            BitConverter.UInt32BitsToSingle(0x3c8efa35));

    // 477ee0. 66ea60(owner,0) is exactly the owner+5c bit10000 test.
}
