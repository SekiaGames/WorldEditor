using System;
namespace ET.StandalonePathing.Abilities;

using Unit;



public partial class CAbilitySleepAlways
{
    // 4f9700, event 80261. Nonzero is the native vt+268 result, not an
    // inferred host "enabled" property. Read flags/counter after that call.
    public void Handle80261(global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        int result=global::ET.OpenWC3.CAbilitySleepSystem.SleepQuery268(projection);
        bool wasSet=(Field20&0x400)!=0;
        if(result!=0)
        {
            if(wasSet)return;
            Field20|=0x400;
            if(Counter3c<=0)projection.SleepStart();
        }
        else if(wasSet)
        {
            Field20&=~0x400;
            projection.SleepWake(true,true);
        }
    }

    // 5006c0, event d01a2. Resolve both contexts before changing subscriptions.
    public void HandleD01a2(int previousPlayer,int player,global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if(unchecked((uint)(player-12))<=2)projection.SleepStart();
        else projection.SleepWake(true,false);
    }

    // 508470, base vt+304. A sleeping owner with an attack ability receives
    // 47a2f0; the base class does not perform the creep's restart search.
    public virtual void HandleD01bf(CUnit owner,global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        if((Field20&0x80)!=0 && owner.AbilityCache.Atka is CAbilityAttack attack)
            projection.SleepReviewAttack();
    }
}



public sealed partial class CAbilityCreepSleep
{
    public override void HandleD01bf(CUnit owner,global::ET.OpenWC3.CAbilitySleepAlways projection)
    {
        base.HandleD01bf(owner,projection);
        if((Field20&0x80)!=0)return;
        object? context=projection.SleepCurrentContext();
        if(context==null||projection.SleepContextTimer(context))return;
        var order=owner.ListOrders;
        if((order.First&order.Last)!=-1 && projection.SleepResolveOrder()!=null)return;
        // 66e650 is a pure gate: +194 equals zero and owner+20 bit1 clear.
        if(owner.ActionState194==0&&(owner.Field20&1)==0)projection.SleepStart();
    }
}
