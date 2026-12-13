namespace ET.OpenWC3.Pathing;


[EnableClass]
public sealed partial class CLrPathingAcc
{
    // 03cac0 -> 10f400: size exponent=0, connectors=0, budget=0x800.
    // Independent of either actor's collision footprint.
    public PathResult FindTransportPath(Vec2 start,Vec2 goal,MovementType movement)
    {
        EnsurePyramid(movement);
        ResetSearchState(movement,0,null,null,null,false,start,false);
        _fine.OrdinaryPresenceUnbaked=true;
        _fine.ChannelShift=0;_fine.FootprintStep=1;_fine.ConnectorsPresent=false;
        _goalPoint=goal;
        if(!ResolveSearchBounds(start,goal,true,out PathResult trivial,true))return trivial;
        return FindPathCore(start,goal,movement,0,null,0x800,null,false,false,null,
            reconstruct:true,ordinaryPresenceUnbaked:true,preparedBounds:true);
    }
}
