using System;
namespace ET.StandalonePathing.Sim;

using Core;
using Unit;

// Runtime sources for 5e59f0's non-d004b/e point/target order arm.
// ReadSearchPoint corresponds to 03e5b0(CUnit+0x164); the range and
// placement callbacks must use that same descriptor and native world frame.

[ET.EnableClass]
public sealed class CantPathAcquisitionContext
    {
    public required Func<CUnit, WorldPt> ReadSearchPoint { get; init; }
    public required Func<CUnit, WorldPt, bool> RangeContains { get; init; }
    public required CantPathOwnerPlacement Placement { get; init; }
    public required Func<CUnit, CantPathCandidateSearchInputs> BuildSearch { get; init; }
    public required Func<global::ET.OpenWC3.COrderTarget> AllocateTargetOrder { get; init; }
}
