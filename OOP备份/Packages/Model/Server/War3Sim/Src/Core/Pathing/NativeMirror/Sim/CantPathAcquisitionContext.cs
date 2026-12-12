using System;
namespace ET.StandalonePathing.Sim;

using Core;
using Unit;


[ET.EnableClass]
public sealed class CantPathAcquisitionContext
    {
    public required Func<CUnit, WorldPt> ReadSearchPoint { get; init; }
    public required Func<CUnit, WorldPt, bool> RangeContains { get; init; }
    public required CantPathOwnerPlacement Placement { get; init; }
    public required Func<CUnit, CantPathCandidateSearchInputs> BuildSearch { get; init; }
    public required Func<global::ET.OpenWC3.COrderTarget> AllocateTargetOrder { get; init; }
}
