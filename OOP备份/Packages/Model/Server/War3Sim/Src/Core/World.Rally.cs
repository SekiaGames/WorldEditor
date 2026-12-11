namespace ET.OpenWC3;



public sealed partial class World
{
    // Host retirement producer routed to CRallyPoint's 01a0 policy. Native task
    // timing, registry invalidation and the final UI services remain separate.
    public void ReleaseRallyTarget(object target)
    {
        if(target==null)return;
        if(target is UnitLegacy unit)unit.NotifyOrderTargetTerminated01A0();
        War3DamageMembers damageMembers = DamageMembers;
        if (damageMembers != null)
            foreach(UnitLegacy producer in War3DamageMembersOps.SnapshotRallyTargeters(damageMembers,target))
                producer.NotifyRallyTarget01A0(target);

    }
}
