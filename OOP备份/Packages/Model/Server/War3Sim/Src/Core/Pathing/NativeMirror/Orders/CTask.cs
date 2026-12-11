namespace ET.StandalonePathing.Orders;

using Unit;

// RTTI: CTaskPoint -> CTask -> CUnitRefList -> CAgentWar3.
// The native +0xc/+0x10 agent identity lives in CAgent; +0x24/+0x28
// links the owner of the previous active task.


public class CTask : CAgentWar3
{
    public override uint VtableVa => 0x6fa4b430;
    public int Handle24 = -1, Handle28 = -1;
    public uint Word30;
}
