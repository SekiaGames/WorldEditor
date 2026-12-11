using System.Collections.Generic;
using ET;
namespace ET.OpenWC3;



public sealed partial class World
{
    EntityRef<War3DamageMembers> _damageMembersRef;

    internal War3DamageMembers DamageMembers
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null) return null;
            if (_damageMembersRef.Entity == null)
            {
                War3DamageMembers state = scene.GetComponent<War3DamageMembers>();
                if (state == null) state = scene.AddComponent<War3DamageMembers>();
                _damageMembersRef = state;
            }
            return _damageMembersRef.Entity;
        }
    }

    internal void OnDamageMemberAdded(UnitLegacy unit)
    {
        RefreshExperienceHero(unit);
        if(unit.RallyWidget is {} target)RegisterRallyTarget(unit,target);
    }


    internal void RefreshExperienceHero(UnitLegacy unit)
    {
        War3DamageMembers state = DamageMembers;
        if (state == null) return;
        if(Units.Contains(unit)&&unit.Abilities.Get<Hero>()!=null)War3DamageMembersOps.AddExperienceHero(this,state,unit);
        else War3DamageMembersOps.RemoveExperienceHero(state,unit);
    }

    internal void RegisterRallyTarget(UnitLegacy owner,object target)
    {
        if(target==null||!Units.Contains(owner))return;
        War3DamageMembers state = DamageMembers;
        if (state == null) return;
        if(state.RallyTargetsByOwner.TryGetValue(owner,out var previous))
        {if(ReferenceEquals(previous,target))return;UnregisterRallyTarget(owner,previous);}
        War3DamageMembersOps.RegisterRallyTarget(this,state,owner,target);
    }

    internal void UnregisterRallyTarget(UnitLegacy owner,object target)
    {
        if(target==null)return;
        War3DamageMembers state = DamageMembers;
        if (state == null) return;
        if(!state.RallyTargetsByOwner.TryGetValue(owner,out var previous)||!ReferenceEquals(previous,target))return;
        War3DamageMembersOps.UnregisterRallyTarget(state,owner,target);
    }

    internal List<Hero> RentExperienceReceivers()
    {
        War3DamageMembers state = DamageMembers;
        return state == null ? new List<Hero>() : War3DamageMembersOps.RentReceivers(state);
    }

    internal void ReturnExperienceReceivers(List<Hero> list)
    {
        if(list==null)return;
        War3DamageMembers state = DamageMembers;
        if (state != null) War3DamageMembersOps.ReturnReceivers(state, list);
    }
}
