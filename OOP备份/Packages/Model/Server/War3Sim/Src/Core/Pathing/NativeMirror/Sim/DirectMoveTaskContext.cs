using System;
namespace ET.StandalonePathing.Sim;

using Orders;
using Unit;

#nullable enable

// Host-provided proxy allocator/registration for the 0xd0198 default branch.
// Each allocation must return a task whose +0xc/+0x10 identity already
// resolves to an owner whose +0x54 agent points to that task.

public sealed record DirectMoveTaskContext
{
    public required Func<int, int, TaskOwner?> ResolveOwner;
    // 6690e0 -> 044150; null means target identity resolution is unavailable.
    public Func<int, int, CAgentWar3?>? ResolveTargetAgent;
    // 46f440(tag Aloa/Adro/Acar,1,0,1,1) uses the registered class hierarchy.
    // A null callback leaves a populated ability chain unresolved.
    public Func<uint, uint, bool>? AbilityClassRelation;
    public required Func<CTaskAction> AllocateAction;
    public required Func<CTask> AllocateBase;
    // 673200 creates the d0006 order after the bit1 cant-path default chain.
    public Func<global::ET.OpenWC3.COrder>? AllocateOrder;
    public CantPathAcquisitionContext? CandidateAcquisition;
    public required Func<TaskOwner, int> CreatePointComponent;
    public Action<CTask>? OnOtherTaskCallback;
    public Action<CUnit>? OnFlag40Effect;
    public Action<object>? ReleaseTimerReference;
    public Action? OnMissingActiveTask;
    public Action? BeforeDefaultTaskChain;
    // 5dd080 -> 678180 -> 65caa0 submits 0xd02a1 through CUnit vt+0x10.
    // The host owns command dispatch; this callback runs before stop placement.
    public Action<CUnit, uint>? DispatchNativeCommand;
    // 5dd080 ability bit 0x4 calls 6607d0 after the active task is advanced.
    // The host owns current-order iteration and dispatch in that function.
    public Action<CUnit>? RefreshOrdersAfterTask;
}
