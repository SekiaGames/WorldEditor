namespace ET.OpenWC3;

public sealed partial class UnitLegacy
{
    UnitMoveRequestState MoveRequestState =>
        EcsUnit.GetComponent<UnitMoveRequestState>() ?? EcsUnit.AddComponent<UnitMoveRequestState>();

    public object OrderCommandIdentity
    {
        get => MoveRequestState.OrderCommandIdentity;
        internal set => MoveRequestState.OrderCommandIdentity = value;
    }

    public int MoveReqId
    {
        get => MoveRequestState.MoveReqId;
        internal set => MoveRequestState.MoveReqId = value;
    }

    internal int MoveReqCellX
    {
        get => MoveRequestState.MoveReqCellX;
        set => MoveRequestState.MoveReqCellX = value;
    }

    internal int MoveReqCellY
    {
        get => MoveRequestState.MoveReqCellY;
        set => MoveRequestState.MoveReqCellY = value;
    }

    internal void ClearYieldTarget()
    {
        UnitMoveRequestState state = MoveRequestState;
        state.MoveReqId = -1;
        state.MoveReqCellX = -1;
        state.MoveReqCellY = -1;
    }
}
