using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;

public sealed class MilitiaTravelOrder : COrder
{
    internal MovementExecution mover;
    internal CPathingFootprint? footprint;
    public ObjectDataAbility Ability{get;}
    public UnitLegacy Hall{get;}
    public bool ToMilitia{get;}
    public MilitiaTravelOrder(ObjectDataAbility ability,UnitLegacy hall,bool militia)
    {
        Ability=ability;Hall=hall;ToMilitia=militia;
        JassOrderId=militia?852071:852651;
    }
}
