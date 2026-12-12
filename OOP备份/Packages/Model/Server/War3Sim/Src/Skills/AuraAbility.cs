using System;
using ET.OpenWC3.Game;
namespace ET.OpenWC3;



public abstract class AuraAbility : Ability
{
    public AuraAbility() { _isPassiveOverride = true; HasPersistentTargetArts = true; }
    // 41c9b0/3d99a0 aura timer dispatch is independent of owner +54.
    public override bool TickRunsWhilePaused=>true;
    float _radiusFallback = 300f;
    public float Radius
    {
        get => Member.Entity is { } member ? member.AuraRadius : _radiusFallback;
        set { _radiusFallback = value; if (Member.Entity is { } member) member.AuraRadius = value; }
    }
    internal float RadiusFallback => _radiusFallback;
    int _allowedTargetsFallback;
    internal TargetFlags AllowedTargets
    {
        get => (TargetFlags)(Member.Entity is { } member ? member.AuraTargets : _allowedTargetsFallback);
        set { if (Member.Entity is { } member) member.AuraTargets = (int)value; else _allowedTargetsFallback = (int)value; }
    }
    internal int AllowedTargetsFallback => _allowedTargetsFallback;
    public float CheckInterval = 2f;
    public bool AffectsAllies = true;    // 光环作用于盟友(虔诚/专注) 还是敌人(减速)
    internal float TickTimer;
    internal int AuraLevel = 1;

    public override string Name => "光环";

    // 3D99A0 checks this before creating OR refreshing any recipient, including
    // self. 4709E0 queries effect +198, not silence or the displayed skin.
    public bool CanBestowInCurrentForm
    {
        get
        {
            if(Owner?.World?.GameplayConfigOrNull?.PolymorphedUnitsBestowAuras!=false)return true;
            var abilities=Owner.Abilities.Items;
            for(int i=0;i<abilities.Count;i++)
                if(abilities[i].IsPolymorphEffect)return false;
            return true;
        }
    }

}
