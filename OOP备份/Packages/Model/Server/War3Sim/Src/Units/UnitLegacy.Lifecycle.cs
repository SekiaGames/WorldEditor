using System;

namespace ET.OpenWC3;



public sealed partial class UnitLegacy
{
    ref WeaponSystem EnsureWeapons()
    {
        if (_weaponsBound.Entity is { } bound)
        {
            if (bound.Data.Owner == null)
                bound.Data = new WeaponSystem { Owner = this };
            return ref bound.Data;
        }
        if (_weaponsFallback.Owner == null)
            _weaponsFallback = new WeaponSystem { Owner = this };
        return ref _weaponsFallback;
    }

    internal ref Ai EnsureAi()
    {
        if (_aiBound.Entity is { } aiBound)
        {
            if (aiBound.Data.Owner == null)
            {
                aiBound.Data = new Ai { Owner = this, AutoAttack = AutoAttackDefault, CanFlee = CanFleeDefault, AcquisitionRange = AcquisitionRangeDefault };
                if (SpawnStartedFlag) aiBound.Data.SpawnInitialize();
            }
            Capabilities |= UnitCapabilities.Ai;
            return ref aiBound.Data;
        }
        throw new InvalidOperationException("UnitLegacy.Ai accessed before unit entity created");
    }

    OrderQueue EnsureOrders()
    {
        if (_ordersBound.Entity is { } ordersBound)
        {
            if (ordersBound.Owner == null)
            {
                ordersBound.Owner = this;
                Capabilities |= UnitCapabilities.Orders;
            }
            return ordersBound;
        }
        throw new InvalidOperationException("UnitLegacy.Orders accessed before unit entity created");
    }

    // 单位加入世界时调用 (World.Spawn 触发): 通知所有组件 OnSpawn
    bool SpawnStartedFlag{get=>EntityFlags?.SpawnStarted??false;set{var s=EnsureFlags();if(s!=null)s.SpawnStarted=value;}}
    bool RemovalStartedFlag{get=>EntityFlags?.RemovalStarted??false;set{var s=EnsureFlags();if(s!=null)s.RemovalStarted=value;}}
    public void OnSpawn()
    {
        if (SpawnStartedFlag || RemovalStartedFlag || FullyRemoved) return;
        SpawnStartedFlag = true;
        Abilities.SpawnInitialize();
        if(HasAi){ref Ai aiStorage=ref AiStorage;aiStorage.SpawnInitialize();}
    }
    // 单位彻底移除时调用: 通知所有组件 OnRemove (在 Death.OnFullyRemoved 里调)
    public void OnRemove()
    {
        if (RemovalStartedFlag) return;
        RemovalStartedFlag = true;
        // Explicit Removed already produced this retirement notification.
        if(!Removed){this.NotifyOrderTargetHidden();World.ReleaseRallyTarget(this);}
        RallyPoint=null;
        if(OrdersRaw.Owner!=null)Orders.CancelAll();
    }

}
